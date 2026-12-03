using HomeHubWeb.Features.Calendar.Logic;
using HomeHubWeb.Features.Calendar.Models;

namespace HomeHubWeb.Tests.Logic;

public sealed class CalendarCalculatorTests
{
    [Theory]
    [InlineData(2026, 2, 28, 4, "2026-02-01", "2026-02-28")]
    [InlineData(2024, 2, 29, 5, "2024-01-28", "2024-03-02")]
    [InlineData(2026, 4, 30, 5, "2026-03-29", "2026-05-02")]
    [InlineData(2026, 8, 31, 6, "2026-07-26", "2026-09-05")]
    [InlineData(2025, 12, 31, 5, "2025-11-30", "2026-01-03")]
    [InlineData(2026, 1, 31, 5, "2025-12-28", "2026-01-31")]
    public void 월의_모든_날짜를_포함하는_일요일부터_토요일까지의_주를_생성한다(
        int year, int month, int days, int weekCount, string first, string last)
    {
        var date = new DateOnly(year, month, 15);

        var weeks = CalendarCalculator.BuildWeeks(date, []);
        var dates = weeks.SelectMany(week => Enumerable.Range(week.Sunday, 7))
            .Select(DateOnly.FromDayNumber).ToArray();

        Assert.Equal(weekCount, weeks.Count);
        Assert.Equal(DateOnly.ParseExact(first, "yyyy-MM-dd"), dates[0]);
        Assert.Equal(DateOnly.ParseExact(last, "yyyy-MM-dd"), dates[^1]);
        Assert.Equal(Enumerable.Range(dates[0].DayNumber, dates.Length), dates.Select(day => day.DayNumber));
        Assert.Equal(days, dates.Count(day => day.Year == year && day.Month == month));
        Assert.All(weeks, week =>
        {
            Assert.Equal(DayOfWeek.Sunday, DateOnly.FromDayNumber(week.Sunday).DayOfWeek);
            Assert.Equal(DayOfWeek.Saturday, DateOnly.FromDayNumber(week.Sunday + 6).DayOfWeek);
        });
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 6)]
    public void 날짜_경계에서도_실제_요일_열에_일정을_배치한다(bool minimum, int column)
    {
        var boundary = minimum ? DateOnly.MinValue : DateOnly.MaxValue;
        var item = 일정("경계", boundary, boundary);

        var weeks = CalendarCalculator.BuildWeeks(boundary, [item]);

        var edgeWeek = minimum ? weeks[0] : weeks[^1];
        Assert.Equal(boundary.DayNumber, edgeWeek.Sunday + column - 1);
        Assert.Equal(new EventSegment(item, column, 1, 2), Assert.Single(edgeWeek.Segments));
        Assert.Single(weeks.SelectMany(week => week.Segments));
    }

    [Fact]
    public void 겹친_일정은_다른_행에_놓고_비어_있는_행은_재사용한다()
    {
        var month = new DateOnly(2026, 2, 1);
        var span = 일정("여러 날", month.AddDays(1), month.AddDays(3));
        var sameDay = 일정("하루", month.AddDays(1), month.AddDays(1));
        var overlap = 일정("종료일과 겹침", month.AddDays(3), month.AddDays(3));
        var reuse = 일정("겹치지 않음", month.AddDays(4), month.AddDays(4));

        var week = CalendarCalculator.BuildWeeks(month, [reuse, sameDay, overlap, span])[0];

        Assert.Equal(2, week.EventRows);
        Assert.Equal(
            [new(span, 2, 3, 2), new(sameDay, 2, 1, 3), new(overlap, 4, 1, 3), new(reuse, 5, 1, 2)],
            week.Segments);
    }

    [Fact]
    public void 월과_주를_넘는_일정은_표시_범위와_주_경계에서_나뉜다()
    {
        var month = new DateOnly(2026, 2, 1);
        var item = 일정("장기 일정", month.AddDays(-2), month.AddDays(9));

        var weeks = CalendarCalculator.BuildWeeks(month, [item]);

        Assert.Equal(new EventSegment(item, 1, 7, 2), Assert.Single(weeks[0].Segments));
        Assert.Equal(new EventSegment(item, 1, 3, 2), Assert.Single(weeks[1].Segments));
        Assert.Empty(weeks.Skip(2).SelectMany(week => week.Segments));
        Assert.Contains(new EventSegment(item, 6, 2, 2),
            CalendarCalculator.BuildWeeks(month.AddMonths(-1), [item])[^1].Segments);
    }

    [Fact]
    public void 일정이_없어도_기본_두_행을_유지한다()
    {
        var month = new DateOnly(2026, 2, 1);

        var weeks = CalendarCalculator.BuildWeeks(month, []);

        Assert.NotEmpty(weeks);
        Assert.All(weeks, week =>
        {
            Assert.Equal(2, week.EventRows);
            Assert.Empty(week.Segments);
        });
    }

    private static CalendarEventModel 일정(string title, DateOnly first, DateOnly last) =>
        new(title, first, last, "sage", null);
}
