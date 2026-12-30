using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HomeHubWeb.Features.Calendar.Models;
using HomeHubWeb.Features.Calendar.Services;

namespace HomeHubWeb.Features.Calendar.ViewModels;

public sealed partial class CalendarViewModel
{
    private CancellationTokenSource? eventTypeRequest;

    [ObservableProperty]
    public partial IReadOnlyList<EventTypeModel> EventTypes { get; private set; } = [];

    [ObservableProperty]
    public partial bool IsEventTypeManagerOpen { get; private set; }

    [ObservableProperty]
    public partial bool IsEventTypeBusy { get; private set; }

    [ObservableProperty]
    public partial string? EventTypeError { get; private set; }

    [ObservableProperty]
    public partial EventTypeInput? EventTypeDraft { get; private set; }

    [ObservableProperty]
    public partial EventTypeModel? EventTypeToDelete { get; private set; }

    private long? editingEventTypeId;

    [RelayCommand]
    private Task OpenEventTypeManagerAsync()
    {
        if (IsEventTypeManagerOpen || IsScheduleImportOpen || IsEventBusy || Draft is not null)
            return Task.CompletedTask;

        ClearEventPanel();
        IsEventTypeManagerOpen = true;
        return ReloadEventTypesAsync();
    }

    [RelayCommand]
    private void CloseEventTypeManager()
    {
        if (!IsEventTypeBusy)
        {
            CancelEventTypeEdit();
            IsEventTypeManagerOpen = false;
        }
    }

    [RelayCommand]
    private Task ReloadEventTypesAsync() =>
        RunEventTypeRequestAsync(LoadEventTypesAsync, "일정 유형을 불러오지 못했습니다.");

    [RelayCommand]
    private void EditEventType(EventTypeModel? item)
    {
        if (IsEventTypeBusy || EventTypeDraft is not null || EventTypeToDelete is not null ||
            (item is not null && !IsEditableEventType(item.Id)))
            return;

        EventTypeError = null;
        editingEventTypeId = item?.Id;
        EventTypeDraft = new EventTypeInput { Name = item?.Name ?? string.Empty, Color = item?.Color };
    }

    [RelayCommand]
    private void ConfirmEventTypeDelete(EventTypeModel item)
    {
        if (IsEventTypeBusy || EventTypeDraft is not null || EventTypeToDelete is not null ||
            !IsEditableEventType(item.Id))
            return;

        EventTypeError = null;
        EventTypeToDelete = item;
    }

    [RelayCommand]
    private void CancelEventTypeEdit()
    {
        if (IsEventTypeBusy)
            return;

        ClearEventTypeEdit();
        EventTypeError = null;
    }

    [RelayCommand]
    private Task SaveEventTypeAsync()
    {
        if (EventTypeDraft is not { } draft ||
            !Validator.TryValidateObject(draft, new ValidationContext(draft), null, validateAllProperties: true))
            return Task.CompletedTask;

        var id = editingEventTypeId;
        if (id is long existingId && !IsEditableEventType(existingId))
            return Task.CompletedTask;

        var input = new EventTypeInput
        {
            Name = draft.Name.Trim(),
            Color = string.IsNullOrWhiteSpace(draft.Color) ? null : draft.Color.Trim()
        };
        return RunEventTypeRequestAsync(token => id is long typeId
            ? eventTypeService.UpdateEventTypeAsync(typeId, input, token)
            : eventTypeService.CreateEventTypeAsync(input, token),
            "일정 유형을 저장하지 못했습니다.", reloadList: true, refreshCalendar: id.HasValue);
    }

    [RelayCommand]
    private Task DeleteEventTypeAsync() =>
        EventTypeToDelete is { } item && IsEditableEventType(item.Id)
            ? RunEventTypeRequestAsync(token => eventTypeService.DeleteEventTypeAsync(item.Id, token),
                "일정 유형을 삭제하지 못했습니다.", reloadList: true, refreshCalendar: true)
            : Task.CompletedTask;

    private bool IsEditableEventType(long id) =>
        EventTypes.Any(item => item.Id == id && !item.IsSystem);

    private void ClearEventTypeEdit()
    {
        EventTypeDraft = null;
        EventTypeToDelete = null;
        editingEventTypeId = null;
    }

    private async Task LoadEventTypesAsync(CancellationToken token)
    {
        EventTypes = [];
        var types = await eventTypeService.GetEventTypesAsync(token);
        token.ThrowIfCancellationRequested();
        EventTypes = types;
    }

    internal void CancelEventTypeRequest() => eventTypeRequest?.Cancel();

    private async Task RunEventTypeRequestAsync(Func<CancellationToken, Task> action, string failure,
        bool reloadList = false, bool refreshCalendar = false)
    {
        if (!IsEventTypeManagerOpen || IsEventTypeBusy)
            return;

        using var request = new CancellationTokenSource();
        eventTypeRequest = request;
        IsEventTypeBusy = true;
        EventTypeError = null;

        try
        {
            await action(request.Token);
            request.Token.ThrowIfCancellationRequested();
            if (reloadList)
            {
                ClearEventTypeEdit();
                failure = "변경 사항은 저장되었지만 일정 유형 목록을 새로 불러오지 못했습니다.";
                var reload = LoadEventTypesAsync(request.Token);
                await Task.WhenAll(reload, refreshCalendar ? LoadEventsAsync(refreshUpcoming: true) : Task.CompletedTask);
            }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or OperationCanceledException)
        {
            EventTypeError = error is EventTypeApiException ? error.Message : failure;
        }
        finally
        {
            eventTypeRequest = null;
            IsEventTypeBusy = false;
        }
    }
}
