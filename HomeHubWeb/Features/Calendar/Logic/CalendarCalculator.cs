using HomeHubWeb.Features.Calendar.Models;

namespace HomeHubWeb.Features.Calendar.Logic;

public static class CalendarCalculator
{
    public static IReadOnlyList<CalendarWeek> BuildWeeks(DateOnly month, IReadOnlyList<CalendarEventModel> events)
    {
        var weeks = new List<CalendarWeek>();
        month = new DateOnly(month.Year, month.Month, 1);
        var firstSunday = month.DayNumber - (int)month.DayOfWeek;
        var lastDayOfMonth = month.DayNumber + DateTime.DaysInMonth(month.Year, month.Month) - 1;

        for (var sunday = firstSunday; sunday <= lastDayOfMonth; sunday += 7)
        {
            weeks.Add(BuildWeek(sunday, events));
        }
        return weeks;
    }

    private static CalendarWeek BuildWeek(int sunday, IReadOnlyList<CalendarEventModel> events)
    {
        var weekStart = DateOnly.FromDayNumber(Math.Max(sunday, DateOnly.MinValue.DayNumber));
        var weekEnd = DateOnly.FromDayNumber(Math.Min(sunday + 6, DateOnly.MaxValue.DayNumber));
        var segments = new List<EventSegment>();
        var lastEndDayByRow = new List<DateOnly>();
        var weekEvents = events
            .Where(item => item.StartDate <= weekEnd && item.EndDate >= weekStart)
            .OrderBy(item => item.StartDate < weekStart ? weekStart : item.StartDate)
            .ThenByDescending(item => item.EndDate > item.StartDate)
            .ThenBy(item => item.StartTime);

        foreach (var item in weekEvents)
        {
            var visibleStart = item.StartDate < weekStart ? weekStart : item.StartDate;
            var visibleEnd = item.EndDate > weekEnd ? weekEnd : item.EndDate;

            var rowIndex = AssignEventRow(lastEndDayByRow, visibleStart, visibleEnd);
            var column = visibleStart.DayNumber - sunday + 1;
            var dayCount = visibleEnd.DayNumber - visibleStart.DayNumber + 1;
            var gridRow = rowIndex + 2; // The first grid row is for day numbers.
            segments.Add(new(item, column, dayCount, gridRow));
        }

        return new(sunday, Math.Max(2, lastEndDayByRow.Count), segments);
    }

    private static int AssignEventRow(List<DateOnly> lastEndDayByRow, DateOnly startDay, DateOnly endDay)
    {
        var reusableRow = lastEndDayByRow.FindIndex(lastEndDay => lastEndDay < startDay);
        if (reusableRow >= 0)
        {
            lastEndDayByRow[reusableRow] = endDay;
            return reusableRow;
        }

        var newRow = lastEndDayByRow.Count;
        lastEndDayByRow.Add(endDay);
        return newRow;
    }
}

public sealed record CalendarWeek(int Sunday, int EventRows, IReadOnlyList<EventSegment> Segments);
public sealed record EventSegment(CalendarEventModel Event, int Column, int Length, int Row);
