using System.Net;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HomeHubWeb.Features.Calendar.Models;

namespace HomeHubWeb.Features.Calendar.ViewModels;

public sealed partial class CalendarViewModel
{
    private CancellationTokenSource? eventRequest;

    [ObservableProperty]
    public partial CalendarEventDetails? EventDetails { get; private set; }

    [ObservableProperty]
    public partial CalendarEventDraft? Draft { get; private set; }

    [ObservableProperty]
    public partial bool IsEventBusy { get; private set; }

    [ObservableProperty]
    public partial bool IsConfirmingDelete { get; private set; }

    [ObservableProperty]
    public partial string? EventError { get; private set; }

    [RelayCommand]
    private void AddEvent()
    {
        if (IsEventBusy)
            return;

        ClearEventPanel();
        Draft = new CalendarEventDraft { StartDate = SelectedDate, EndDate = SelectedDate };
    }

    [RelayCommand]
    private Task OpenEventAsync(long id)
    {
        if (IsEventBusy || id <= 0)
            return Task.CompletedTask;

        ClearEventPanel();
        return RunEventRequestAsync(async token =>
        {
            var details = await eventService.GetEventAsync(id, token);
            token.ThrowIfCancellationRequested();
            EventDetails = details;
        }, "일정 상세 정보를 불러오지 못했습니다.");
    }

    [RelayCommand]
    private void EditEvent()
    {
        if (IsEventBusy || EventDetails is not { } item)
            return;

        EventError = null;
        IsConfirmingDelete = false;
        Draft = new CalendarEventDraft
        {
            Title = item.Title,
            Description = item.Description,
            StartDate = item.StartDate,
            EndDate = item.EndDate,
            StartTime = item.StartTime,
            EndTime = item.EndTime,
            IsAllDay = item.IsAllDay,
            Color = item.Color
        };
    }

    [RelayCommand]
    private void CancelEdit()
    {
        if (IsEventBusy)
            return;

        Draft = null;
        EventError = null;
    }

    [RelayCommand]
    private Task SaveEventAsync()
    {
        if (IsEventBusy || Draft is not { } draft)
            return Task.CompletedTask;

        var input = draft.ToInput();
        var id = EventDetails?.Id;
        return RunEventRequestAsync(token => id is long eventId
            ? eventService.UpdateEventAsync(eventId, input, token)
            : eventService.CreateEventAsync(input, token),
            "일정을 저장하지 못했습니다.", refresh: true);
    }

    [RelayCommand]
    private void ConfirmDelete()
    {
        if (IsEventBusy || EventDetails is null)
            return;

        EventError = null;
        IsConfirmingDelete = true;
    }

    [RelayCommand]
    private void CancelDelete()
    {
        if (IsEventBusy)
            return;

        IsConfirmingDelete = false;
        EventError = null;
    }

    [RelayCommand]
    private Task DeleteEventAsync()
    {
        if (IsEventBusy || !IsConfirmingDelete || EventDetails is not { } item)
            return Task.CompletedTask;

        return RunEventRequestAsync(token => eventService.DeleteEventAsync(item.Id, token),
            "일정을 삭제하지 못했습니다.", refresh: true);
    }

    [RelayCommand]
    private void CloseEvent()
    {
        if (!IsEventBusy)
            ClearEventPanel();
    }

    private void ClearEventPanel()
    {
        Draft = null;
        EventDetails = null;
        IsConfirmingDelete = false;
        EventError = null;
    }

    internal void CancelEventRequest() => eventRequest?.Cancel();

    private async Task RunEventRequestAsync(Func<CancellationToken, Task> action, string failure, bool refresh = false)
    {
        using var request = new CancellationTokenSource();
        eventRequest = request;
        IsEventBusy = true;
        EventError = null;
        try
        {
            await action(request.Token);
            if (refresh && !request.IsCancellationRequested)
            {
                ClearEventPanel();
                await LoadEventsAsync();
            }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or OperationCanceledException)
        {
            EventError = error switch
            {
                HttpRequestException { StatusCode: HttpStatusCode.NotFound } => "일정을 찾을 수 없습니다.",
                HttpRequestException { StatusCode: HttpStatusCode.BadRequest } => $"{failure} 입력 내용을 확인하세요.",
                _ => failure
            };
        }
        finally
        {
            eventRequest = null;
            IsEventBusy = false;
        }
    }
}
