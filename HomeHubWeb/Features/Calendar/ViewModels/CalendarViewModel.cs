using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HomeHubWeb.Features.Calendar.Logic;
using HomeHubWeb.Features.Calendar.Models;
using HomeHubWeb.Features.Calendar.Services;

namespace HomeHubWeb.Features.Calendar.ViewModels;

public sealed partial class CalendarViewModel : ObservableObject
{
    private readonly ICalendarEventService eventService;
    private readonly EventTypeApiService eventTypeService;
    private readonly ScheduleImportApiService scheduleImportService;
    private CancellationTokenSource? currentRequest;

    #region Constructors

    public CalendarViewModel(ICalendarEventService eventService, EventTypeApiService eventTypeService,
        ScheduleImportApiService scheduleImportService)
        : this(eventService, eventTypeService, scheduleImportService, DateOnly.FromDateTime(DateTime.Now))
    {
    }

    internal CalendarViewModel(ICalendarEventService eventService, EventTypeApiService eventTypeService,
        ScheduleImportApiService scheduleImportService, DateOnly today)
    {
        this.eventService = eventService;
        this.eventTypeService = eventTypeService;
        this.scheduleImportService = scheduleImportService;
        Today = today;
        SelectedDate = today;
        Month = new DateOnly(today.Year, today.Month, 1);
        Weeks = CalendarCalculator.BuildWeeks(Month, []);
    }

    #endregion


    #region Bindable Properties

    [ObservableProperty]
    public partial DateOnly Today { get; private set; }

    public DateOnly? Tomorrow => Today < DateOnly.MaxValue ? Today.AddDays(1) : null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviousMonthCommand))]
    [NotifyCanExecuteChangedFor(nameof(NextMonthCommand))]
    public partial DateOnly Month { get; private set; }

    [ObservableProperty]
    public partial DateOnly SelectedDate { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<CalendarWeek> Weeks { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<CalendarEventModel> TodayEvents { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<CalendarEventModel> TomorrowEvents { get; private set; } = [];

    [ObservableProperty]
    public partial DateOnly? UpcomingEventsDate { get; private set; }

    [ObservableProperty]
    public partial bool UpcomingEventsFailed { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RetryCommand))]
    public partial string? LoadError { get; private set; }

    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    #endregion


    public Task InitializeAsync() => LoadEventsAsync();

    public void CancelLoading()
    {
        var request = currentRequest;
        currentRequest = null;
        request?.Cancel();
        IsLoading = false;
    }

    #region Commands

    private bool CanMovePrevious() => Month > DateOnly.MinValue;

    private bool CanMoveNext() => Month.Year < DateOnly.MaxValue.Year || Month.Month < 12;

    private bool CanRetry() => LoadError is not null;

    [RelayCommand(CanExecute = nameof(CanMovePrevious), AllowConcurrentExecutions = true)]
    private Task PreviousMonthAsync() => SelectDateAsync(Month.AddMonths(-1));

    [RelayCommand(CanExecute = nameof(CanMoveNext), AllowConcurrentExecutions = true)]
    private Task NextMonthAsync() => SelectDateAsync(Month.AddMonths(1));

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task GoToTodayAsync()
    {
        Today = DateOnly.FromDateTime(DateTime.Now);
        var sameMonth = Month.Year == Today.Year && Month.Month == Today.Month;
        var selection = SelectDateAsync(Today);
        return sameMonth && UpcomingEventsDate != Today ? LoadEventsAsync() : selection;
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task SelectDateAsync(DateOnly date)
    {
        SelectedDate = date;
        var displayMonth = new DateOnly(date.Year, date.Month, 1);
        if (displayMonth == Month)
            return Task.CompletedTask;

        Month = displayMonth;
        Weeks = CalendarCalculator.BuildWeeks(displayMonth, []);
        return LoadEventsAsync();
    }

    [RelayCommand(CanExecute = nameof(CanRetry), AllowConcurrentExecutions = true)]
    private Task RetryAsync() => LoadEventsAsync();

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RetryUpcomingAsync() => LoadEventsAsync(refreshUpcoming: true);

    public IReadOnlyList<CalendarEventModel> GetEventsForDate(DateOnly date) =>
        OrderDayEvents(Weeks.FirstOrDefault(week => date.DayNumber >= week.Sunday && date.DayNumber - week.Sunday < 7)
            ?.Segments.Select(segment => segment.Event) ?? [], date);

    private static IReadOnlyList<CalendarEventModel> OrderDayEvents(IEnumerable<CalendarEventModel> events, DateOnly date) =>
        events.Where(item => item.StartDate <= date && date <= item.EndDate)
            .OrderBy(item => item.StartTime).ToArray();

    #endregion


    private async Task LoadEventsAsync(bool refreshUpcoming = false)
    {
        var month = Month;
        var today = Today;
        var upcomingEnd = Tomorrow ?? today;
        var startDate = DateOnly.FromDayNumber(Math.Max(Weeks[0].Sunday, DateOnly.MinValue.DayNumber));
        var endDate = DateOnly.FromDayNumber(Math.Min(Weeks[^1].Sunday + 6, DateOnly.MaxValue.DayNumber));

        using var request = new CancellationTokenSource();
        var previousRequest = currentRequest;
        currentRequest = request;
        previousRequest?.Cancel();

        LoadError = null;
        IsLoading = true;
        if (refreshUpcoming)
            UpcomingEventsDate = null;
        var includesUpcoming = startDate <= today && upcomingEnd <= endDate;
        if (includesUpcoming || UpcomingEventsDate != today)
            UpcomingEventsFailed = false;
        var upcomingLoad = !includesUpcoming && UpcomingEventsDate != today
            ? LoadUpcomingEventsAsync(today, upcomingEnd, request)
            : Task.CompletedTask;

        try
        {
            var events = await eventService.GetEventsAsync(startDate, endDate, request.Token);
            if (currentRequest == request)
            {
                Weeks = CalendarCalculator.BuildWeeks(month, events);
                if (includesUpcoming && Today == today)
                    SetUpcomingEvents(today, events);
            }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            // Navigation or component disposal superseded this request.
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or OperationCanceledException)
        {
            if (currentRequest == request)
            {
                LoadError = "일정을 불러오지 못했습니다.";
                if (includesUpcoming && Today == today)
                    UpcomingEventsFailed = true;
            }
        }
        finally
        {
            await upcomingLoad;
            if (currentRequest == request)
            {
                currentRequest = null;
                IsLoading = false;
            }
        }
    }

    private async Task LoadUpcomingEventsAsync(DateOnly today, DateOnly end, CancellationTokenSource request)
    {
        try
        {
            var events = await eventService.GetEventsAsync(today, end, request.Token);
            if (currentRequest == request && Today == today)
                SetUpcomingEvents(today, events);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or OperationCanceledException)
        {
            if (currentRequest == request && Today == today)
                UpcomingEventsFailed = true;
        }
    }

    private void SetUpcomingEvents(DateOnly today, IReadOnlyList<CalendarEventModel> events)
    {
        TodayEvents = OrderDayEvents(events, today);
        TomorrowEvents = Tomorrow is { } tomorrow ? OrderDayEvents(events, tomorrow) : [];
        UpcomingEventsDate = today;
    }
}
