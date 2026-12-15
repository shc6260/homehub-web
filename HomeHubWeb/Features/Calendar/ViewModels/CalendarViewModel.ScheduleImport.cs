using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HomeHubWeb.Features.Calendar.Models;
using HomeHubWeb.Features.Calendar.Services;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace HomeHubWeb.Features.Calendar.ViewModels;

public enum ScheduleImportOperation { ReadingImage, Analyzing, LoadingOptions, Comparing, Applying }

public sealed partial class CalendarViewModel
{
    internal const int MaxScheduleImageBytes = 10 * 1024 * 1024;
    private CancellationTokenSource? scheduleImportRequest;
    private ScheduleImportRequest? comparedInput;

    [ObservableProperty] public partial bool IsScheduleImportOpen { get; private set; }
    [ObservableProperty] public partial ScheduleImportOperation? ImportOperation { get; private set; }
    [ObservableProperty] public partial ScheduleImage? ImportImage { get; private set; }
    [ObservableProperty] public partial ScheduleExtraction? Extraction { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<ImportScheduleDraft> ImportSchedules { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<ImportSource> ImportSources { get; private set; } = [];
    [ObservableProperty] public partial bool ImportOptionsLoaded { get; private set; }
    [ObservableProperty] public partial long? ImportEventTypeId { get; set; }
    [ObservableProperty] public partial string ImportSourceName { get; set; } = "";
    [ObservableProperty] public partial int ImportYear { get; private set; }
    [ObservableProperty] public partial ScheduleImportPreview? ImportPreview { get; private set; }
    [ObservableProperty] public partial bool IsConfirmingImport { get; private set; }
    [ObservableProperty] public partial string? ImportError { get; private set; }
    [ObservableProperty] public partial string? ImportNotice { get; private set; }

    public bool CanApplyImport => ImportOperation is null && comparedInput is not null &&
        ImportPreview is { Counts.Conflicts: 0, PreviewToken.Length: > 0 };

    [RelayCommand]
    private void OpenScheduleImport()
    {
        if (IsScheduleImportOpen || ImportOperation is not null || IsEventTypeManagerOpen || IsEventBusy || Draft is not null)
            return;

        ClearEventPanel();
        ImportNotice = null;
        ImportYear = Month.Year;
        IsScheduleImportOpen = true;
    }

    [RelayCommand]
    private void CloseScheduleImport()
    {
        if (ImportOperation == ScheduleImportOperation.Applying)
            return;

        CancelScheduleImportRequest();
        ResetImport();
        IsScheduleImportOpen = false;
    }

    [RelayCommand]
    private void RemoveImportImage()
    {
        if (ImportOperation == ScheduleImportOperation.Applying)
            return;

        CancelScheduleImportRequest();
        ResetImport();
    }

    internal async Task SelectImportImageAsync(IBrowserFile file)
    {
        if (!IsScheduleImportOpen || ImportOperation == ScheduleImportOperation.Applying)
            return;

        RemoveImportImage();
        if (file.Size is <= 0 or > MaxScheduleImageBytes)
        {
            ImportError = "비어 있지 않은 10 MiB 이하의 이미지를 선택하세요.";
            return;
        }

        await RunImportAsync(ScheduleImportOperation.ReadingImage, "이미지 파일을 읽지 못했습니다.", async token =>
        {
            using var stream = file.OpenReadStream(MaxScheduleImageBytes, token);
            using var buffer = new MemoryStream((int)file.Size);
            await stream.CopyToAsync(buffer, token);
            token.ThrowIfCancellationRequested();
            var bytes = buffer.ToArray();
            var mediaType = DetectImageType(bytes);
            if (mediaType is null || !string.Equals(file.ContentType, mediaType, StringComparison.OrdinalIgnoreCase))
            {
                ImportError = "PNG, JPEG 또는 정지 WebP 이미지가 필요합니다.";
                return;
            }

            var extension = mediaType == "image/jpeg" ? "jpg" : mediaType["image/".Length..];
            ImportImage = new ScheduleImage($"schedule.{extension}", mediaType, bytes);
        });
    }

    [RelayCommand]
    private async Task AnalyzeImportImageAsync()
    {
        if (ImportImage is not { } image || ImportOperation is not null)
            return;

        Extraction = null;
        ScheduleExtraction? completedAnalysis = null;
        await RunImportAsync(ScheduleImportOperation.Analyzing, "이미지 분석 요청에 실패했습니다.", async token =>
        {
            var result = await scheduleImportService.ExtractAsync(image, token);
            token.ThrowIfCancellationRequested();
            Extraction = result;
            if (result.Status == ExtractionStatus.FAILED)
                return;

            ImportSchedules = result.Schedules.Select(row => new ImportScheduleDraft(row,
                CreateImportDate(ImportYear, row.Month, row.Day), row.WorkStatus == WorkStatus.OFF ? "" : "근무",
                ParseImportTime(row.StartTime), ParseImportTime(row.EndTime), row.WorkStatus,
                row.WorkStatus != WorkStatus.UNCERTAIN)).ToArray();
            ImportImage = null;
            completedAnalysis = result;
        });

        if (IsScheduleImportOpen && completedAnalysis is not null && ReferenceEquals(Extraction, completedAnalysis))
            await ReloadImportOptionsAsync();
    }

    [RelayCommand]
    private void CancelImportAnalysis()
    {
        if (ImportOperation == ScheduleImportOperation.Analyzing)
            CancelScheduleImportRequest();
    }

    [RelayCommand]
    private Task ReloadImportOptionsAsync() =>
        RunImportAsync(ScheduleImportOperation.LoadingOptions, "일정 유형과 반영 대상 목록을 불러오지 못했습니다.", async token =>
        {
            ImportOptionsLoaded = false;
            var sources = scheduleImportService.GetSourcesAsync(token);
            await Task.WhenAll(LoadEventTypesAsync(token), sources);
            token.ThrowIfCancellationRequested();
            ImportSources = await sources;
            ImportOptionsLoaded = true;
        });

    internal void ChangeImportYear(int year)
    {
        if (year is < 1 or > 9999 || year == ImportYear || ImportOperation == ScheduleImportOperation.Applying)
            return;

        var delta = year - ImportYear;
        ImportYear = year;
        ImportSchedules = ImportSchedules.Select(row => row with
        {
            Date = row.Date is { } date
                ? CreateImportDate(date.Year + delta, date.Month, date.Day)
                : CreateImportDate(year, row.Original.Month, row.Original.Day)
        }).ToArray();
        InvalidateImportPreview();
    }

    internal void ChangeImportRow(int index, ImportScheduleDraft row)
    {
        if (ImportOperation == ScheduleImportOperation.Applying || ImportSchedules[index] == row)
            return;

        if (row.WorkStatus != ImportSchedules[index].WorkStatus)
            row = row with { Include = false };
        if (row.WorkStatus == WorkStatus.OFF)
            row = row with { StartTime = null, EndTime = null };
        if (row.WorkStatus == WorkStatus.UNCERTAIN)
            row = row with { Include = false };

        var updated = ImportSchedules.ToArray();
        updated[index] = row;
        ImportSchedules = updated;
        InvalidateImportPreview();
    }

    partial void OnImportEventTypeIdChanged(long? value) => InvalidateImportPreview();
    partial void OnImportSourceNameChanged(string value) => InvalidateImportPreview();

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task CompareScheduleImportAsync()
    {
        if (ImportOperation is not null || !ImportOptionsLoaded)
            return Task.CompletedTask;

        InvalidateImportPreview();
        var request = BuildImportRequest();
        if (request is null)
            return Task.CompletedTask;

        return RunImportAsync(ScheduleImportOperation.Comparing, "일정 미리보기를 불러오지 못했습니다.", async token =>
        {
            var preview = await scheduleImportService.PreviewAsync(request, token);
            token.ThrowIfCancellationRequested();
            comparedInput = request;
            ImportPreview = preview;
        });
    }

    [RelayCommand]
    private void ConfirmScheduleImport()
    {
        if (CanApplyImport)
            IsConfirmingImport = true;
    }

    [RelayCommand]
    private void CancelImportConfirmation() => IsConfirmingImport = false;

    [RelayCommand]
    private Task ApplyScheduleImportAsync()
    {
        if (!IsConfirmingImport || !CanApplyImport || comparedInput is not { } input ||
            ImportPreview?.PreviewToken is not { } previewToken)
            return Task.CompletedTask;

        IsConfirmingImport = false;
        var request = new ApplyScheduleImportRequest(input.EventTypeId, input.ImportSourceName,
            input.Schedules, previewToken);
        return RunImportAsync(ScheduleImportOperation.Applying, "일정을 반영하지 못했습니다.", async token =>
        {
            var result = await scheduleImportService.ApplyAsync(request, token);
            token.ThrowIfCancellationRequested();
            ResetImport();
            IsScheduleImportOpen = false;
            ImportNotice = $"일정을 반영했습니다. 신규 {result.Counts.Inserted}건, 변경 {result.Counts.Updated}건, 삭제 {result.Counts.Deleted}건";
            try
            {
                var sources = scheduleImportService.GetSourcesAsync(token);
                await Task.WhenAll(LoadEventsAsync(), sources);
                token.ThrowIfCancellationRequested();
                ImportSources = await sources;
            }
            catch (Exception error) when (!token.IsCancellationRequested &&
                error is (HttpRequestException or JsonException or OperationCanceledException))
            {
                ImportNotice += " · 반영 대상 목록을 새로 불러오지 못했습니다.";
            }
        });
    }

    private ScheduleImportRequest? BuildImportRequest()
    {
        if (ImportEventTypeId is not long typeId || !EventTypes.Any(type => type.Id == typeId))
            return InvalidImport("일정 유형을 선택하세요.");

        var source = ImportSourceName.Trim();
        if (source.Length == 0 || source.EnumerateRunes().Count() > 100 || source.Contains('\0'))
            return InvalidImport("반영 대상 이름은 1자 이상 100자 이하여야 합니다.");

        var rows = new List<ConfirmedSchedule>();
        var dates = new HashSet<DateOnly>();
        foreach (var row in ImportSchedules.Where(row => row.Include && row.WorkStatus != WorkStatus.UNCERTAIN))
        {
            if (row.Date is not { } date || date == DateOnly.MinValue || !dates.Add(date))
                return InvalidImport("반영할 날짜를 입력하고 중복 날짜를 확인하세요.");

            if (row.WorkStatus == WorkStatus.OFF)
            {
                rows.Add(new(date, null, null, null, WorkStatus.OFF, false));
                continue;
            }

            var title = row.Title.Trim();
            if (title.Length is 0 or > 200 || title.Contains('\0') || row.StartTime is not { } start ||
                row.EndTime is not { } end || start == end || (date == DateOnly.MaxValue && end < start))
                return InvalidImport($"{date:yyyy-MM-dd} 근무 일정의 제목과 시작·종료 시간을 확인하세요.");

            rows.Add(new(date, title, FormatImportTime(start), FormatImportTime(end), WorkStatus.WORK, false));
        }

        return rows.Count == 0
            ? InvalidImport("반영할 날짜를 하나 이상 선택하세요.")
            : new(typeId, source, rows.OrderBy(row => row.Date).ToArray());
    }

    private ScheduleImportRequest? InvalidImport(string error)
    {
        ImportError = error;
        return null;
    }

    private void InvalidateImportPreview()
    {
        if (ImportOperation == ScheduleImportOperation.Comparing)
            CancelScheduleImportRequest();

        comparedInput = null;
        ImportPreview = null;
        IsConfirmingImport = false;
        ImportError = null;
    }

    private void ResetImport()
    {
        ImportImage = null;
        Extraction = null;
        ImportSchedules = [];
        ImportSources = [];
        ImportOptionsLoaded = false;
        ImportEventTypeId = null;
        ImportSourceName = "";
        InvalidateImportPreview();
    }

    internal void CancelScheduleImportRequest()
    {
        var request = scheduleImportRequest;
        scheduleImportRequest = null;
        request?.Cancel();
        ImportOperation = null;
    }

    private async Task RunImportAsync(ScheduleImportOperation operation, string failure, Func<CancellationToken, Task> action)
    {
        if (!IsScheduleImportOpen || ImportOperation is not null)
            return;

        using var request = new CancellationTokenSource();
        scheduleImportRequest = request;
        ImportOperation = operation;
        ImportError = null;
        try
        {
            await action(request.Token);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or IOException or OperationCanceledException ||
            operation == ScheduleImportOperation.ReadingImage && error is JSException)
        {
            if (scheduleImportRequest != request)
                return;

            if (operation == ScheduleImportOperation.Applying && error is HttpRequestException { StatusCode: HttpStatusCode.Conflict })
            {
                InvalidateImportPreview();
                ImportError = "기존 일정이 변경되었거나 미리보기 유효 시간이 지났습니다. 다시 비교해 주세요.";
            }
            else if (error is OperationCanceledException or
                HttpRequestException { StatusCode: HttpStatusCode.GatewayTimeout or HttpStatusCode.RequestTimeout })
            {
                ImportError = $"{failure} 요청 시간이 초과되었습니다.";
            }
            else
            {
                var message = (error as ScheduleImportApiException)?.ServerMessage;
                ImportError = string.IsNullOrWhiteSpace(message) ? failure : $"{failure} {message}";
            }
        }
        finally
        {
            if (scheduleImportRequest == request)
            {
                scheduleImportRequest = null;
                ImportOperation = null;
            }
        }
    }

    internal static TimeOnly? ParseImportTime(string? value) =>
        TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;

    internal static string FormatImportTime(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    internal static DateOnly? ParseImportDate(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static DateOnly? CreateImportDate(int year, int month, int day) =>
        year is >= 1 and <= 9999 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month)
            ? new DateOnly(year, month, day) : null;

    private static string? DetectImageType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 33 && bytes.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
            bytes[12..16].SequenceEqual("IHDR"u8) && bytes[^8..^4].SequenceEqual("IEND"u8))
            return "image/png";

        if (bytes.Length >= 11 && bytes.StartsWith(new byte[] { 255, 216, 255 }) &&
            bytes.EndsWith(new byte[] { 255, 217 }))
            return "image/jpeg";

        if (bytes.Length >= 20 && bytes.StartsWith("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8) &&
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..8]) == bytes.Length - 8 &&
            (bytes[12..16].SequenceEqual("VP8 "u8) || bytes[12..16].SequenceEqual("VP8L"u8) ||
             (bytes[12..16].SequenceEqual("VP8X"u8) && bytes.Length >= 30 && (bytes[20] & 2) == 0)))
            return "image/webp";

        return null;
    }
}
