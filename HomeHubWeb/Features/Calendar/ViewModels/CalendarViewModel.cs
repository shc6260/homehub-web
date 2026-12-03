using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HomeHubWeb.Features.Calendar.Logic;
using HomeHubWeb.Features.Calendar.Models;
using HomeHubWeb.Features.Calendar.Services;

namespace HomeHubWeb.Features.Calendar.ViewModels;

public sealed partial class CalendarViewModel : ObservableObject
{
    #region Constructors

    public CalendarViewModel(MockCalendarEventService mockEvents)
        : this(mockEvents, DateOnly.FromDateTime(DateTime.Now))
    {
    }

    internal CalendarViewModel(MockCalendarEventService mockEvents, DateOnly today)
    {
        Today = today;
        Events = mockEvents.GetEvents(Today);
        SelectedDate = Today;
        Month = new DateOnly(Today.Year, Today.Month, 1);
        Weeks = CalendarCalculator.BuildWeeks(Month, Events);
    }

    #endregion


    #region Bindable Properties

    [ObservableProperty]
    public partial DateOnly Today { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviousMonthCommand))]
    [NotifyCanExecuteChangedFor(nameof(NextMonthCommand))]
    public partial DateOnly Month { get; private set; }

    [ObservableProperty]
    public partial DateOnly SelectedDate { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<CalendarWeek> Weeks { get; private set; }

    public IReadOnlyList<CalendarEventModel> Events { get; }

    #endregion


    #region Commands
    
    private bool CanMovePrevious() => Month > DateOnly.MinValue;

    private bool CanMoveNext() => Month.Year < DateOnly.MaxValue.Year || Month.Month < 12;

    [RelayCommand(CanExecute = nameof(CanMovePrevious))]
    private void PreviousMonth() => SelectDate(Month.AddMonths(-1));

    [RelayCommand(CanExecute = nameof(CanMoveNext))]
    private void NextMonth() => SelectDate(Month.AddMonths(1));

    [RelayCommand]
    private void GoToToday()
    {
        Today = DateOnly.FromDateTime(DateTime.Now);
        SelectDate(Today);
    }

    [RelayCommand]
    private void SelectDate(DateOnly date)
    {
        SelectedDate = date;
        var displayMonth = new DateOnly(date.Year, date.Month, 1);
        if (displayMonth == Month)
            return;

        Month = displayMonth;
        Weeks = CalendarCalculator.BuildWeeks(displayMonth, Events);
    }

    #endregion
}
