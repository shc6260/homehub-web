using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using HomeHubWeb.Features.Calendar.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace HomeHubWeb.Pages;

public partial class MonthCalendar
{
    private static readonly string[] Weekdays = ["일", "월", "화", "수", "목", "금", "토"];
    private const string AddButtonId = "calendar-add-event";
    private const string TodayDateId = "calendar-today-date";
    private bool dateAgendaOpen;
    private bool focusTodayAfterRender;
    private string? dialogTrigger;
    private string? renderedEventStage;

    [Inject]
    private IJSRuntime JS { get; set; } = default!;

    protected override Task OnInitializedAsync() => ViewModel.InitializeAsync();

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var eventStage = ViewModel.Draft is not null ? "edit" :
            ViewModel.IsConfirmingDelete ? "delete" :
            ViewModel.EventDetails is not null ? "details" :
            ViewModel.EventError is not null ? "error" :
            ViewModel.IsEventBusy ? "loading" : null;

        if (eventStage is not null && eventStage != renderedEventStage)
        {
            renderedEventStage = eventStage;
            await JS.InvokeVoidAsync("homeHubCalendar.focus", "calendar-event-heading");
        }
        else if (eventStage is null)
        {
            renderedEventStage = null;
            if (!ViewModel.IsScheduleImportOpen && ViewModel.ImportOperation is null && dialogTrigger is { } trigger)
            {
                dialogTrigger = null;
                await JS.InvokeVoidAsync("homeHubCalendar.focus", trigger, AddButtonId);
            }
        }

        if (focusTodayAfterRender)
        {
            focusTodayAfterRender = false;
            await JS.InvokeVoidAsync("homeHubCalendar.focus", TodayDateId);
        }
    }

    private Task SelectDay(DateOnly date)
    {
        dateAgendaOpen = date != ViewModel.Today;
        return ExecuteCommandAsync(ViewModel.SelectDateCommand, date);
    }

    private Task MoveMonth(IAsyncRelayCommand command)
    {
        dateAgendaOpen = false;
        return ExecuteCommandAsync(command);
    }

    private Task GoToToday()
    {
        dateAgendaOpen = false;
        return ExecuteCommandAsync(ViewModel.GoToTodayCommand);
    }

    private Task CloseDateAgenda()
    {
        focusTodayAfterRender = true;
        return SelectDay(ViewModel.Today);
    }

    private Task HandleDateAgendaKey(KeyboardEventArgs args) =>
        args.Key == "Escape" ? CloseDateAgenda() : Task.CompletedTask;

    private static string AgendaTime(CalendarEventModel item) => (item.StartTime, item.EndTime) switch
    {
        ({ } start, { } end) => $"{start.ToString("HH:mm")}–{end.ToString("HH:mm")}",
        ({ } start, null) => start.ToString("HH:mm"),
        _ => "종일"
    };

    private Task OpenAddEvent()
    {
        dialogTrigger = AddButtonId;
        return ExecuteCommandAsync(ViewModel.AddEventCommand);
    }

    private Task OpenEvent(long id, string chipId)
    {
        dialogTrigger = chipId;
        return ExecuteCommandAsync(ViewModel.OpenEventCommand, id);
    }

    private void OpenScheduleImport()
    {
        dialogTrigger = "calendar-import-schedule";
        ExecuteCommand(ViewModel.OpenScheduleImportCommand);
    }

    private void HandleEventPanelKey(KeyboardEventArgs args)
    {
        if (args.Key != "Escape" || ViewModel.IsEventBusy)
            return;

        if (ViewModel.IsConfirmingDelete)
            ExecuteCommand(ViewModel.CancelDeleteCommand);
        else if (ViewModel.Draft is not null)
            ExecuteCommand(ViewModel.CancelEditCommand);
        else
            ExecuteCommand(ViewModel.CloseEventCommand);
    }

    private static string EventChipLabel(CalendarEventModel item)
    {
        var dates = item.StartDate == item.EndDate
            ? $"{item.StartDate:yyyy년 M월 d일}"
            : $"{item.StartDate:yyyy년 M월 d일}부터 {item.EndDate:yyyy년 M월 d일}까지";
        var times = item.StartTime is { } start ? $", {start.ToString("HH:mm")}" : "";
        if (item.StartTime is not null && item.EndTime is { } end)
            times += $"부터 {end.ToString("HH:mm")}까지";
        var type = string.IsNullOrWhiteSpace(item.EventTypeName) ? "" : $", {item.EventTypeName}";
        return $"{dates}{times}{type}, {item.Title}";
    }

    protected override void DisposeCore()
    {
        ViewModel.CancelEventRequest();
        ViewModel.CancelEventTypeRequest();
        ViewModel.CancelScheduleImportRequest();
        ViewModel.CancelLoading();
    }

    private static string PaletteClass(string? color) => color switch
    {
        "sage" or "blue" or "rose" or "amber" or "lavender" => color,
        _ => "sage"
    };

    private static string? CustomColorStyle(string? color)
    {
        if (color is not { Length: 7 } || color[0] != '#' ||
            !int.TryParse(color.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
            return null;

        var red = MixWithWhite((rgb >> 16) & 0xff);
        var green = MixWithWhite((rgb >> 8) & 0xff);
        var blue = MixWithWhite(rgb & 0xff);
        return $"; --event-dot:{color}; --event-bg:#{red:X2}{green:X2}{blue:X2}";

        static int MixWithWhite(int channel) => (int)Math.Round(channel * 0.18 + 255 * 0.82, MidpointRounding.AwayFromZero);
    }
}
