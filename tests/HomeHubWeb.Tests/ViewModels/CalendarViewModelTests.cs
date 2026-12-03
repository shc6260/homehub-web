using HomeHubWeb.Features.Calendar.Services;
using HomeHubWeb.Features.Calendar.ViewModels;

namespace HomeHubWeb.Tests.ViewModels;

public sealed class CalendarViewModelTests
{
    private static readonly DateOnly 기준일 = new(2026, 2, 10);

    [Fact]
    public void 초기_선택일과_표시_월은_현재_날짜를_따른다()
    {
        var model = 모델(기준일);

        Assert.Equal(기준일, model.Today);
        Assert.Equal(기준일, model.SelectedDate);
        Assert.Equal(new DateOnly(2026, 2, 1), model.Month);
        Assert.Equal(4, model.Weeks.Count);
        Assert.Contains(model.Events, item => item.Title == "택배 수령" && item.StartDate == 기준일);
    }

    [Theory]
    [InlineData(2026, 2, false, 2026, 1)]
    [InlineData(2026, 2, true, 2026, 3)]
    [InlineData(2026, 1, false, 2025, 12)]
    [InlineData(2025, 12, true, 2026, 1)]
    public void 월_이동은_대상_월의_첫날을_선택하고_주차를_갱신한다(
        int year, int month, bool next, int expectedYear, int expectedMonth)
    {
        var model = 모델(new DateOnly(year, month, 15));
        var oldWeeks = model.Weeks;
        var command = next ? model.NextMonthCommand : model.PreviousMonthCommand;
        var expected = new DateOnly(expectedYear, expectedMonth, 1);

        Assert.True(command.CanExecute(null));
        command.Execute(null);

        Assert.Equal(expected, model.Month);
        Assert.Equal(expected, model.SelectedDate);
        Assert.NotSame(oldWeeks, model.Weeks);
        Assert.Equal(expected.DayNumber - (int)expected.DayOfWeek, model.Weeks[0].Sunday);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 날짜_선택은_표시_월이_달라질_때만_주차를_갱신한다(bool differentMonth)
    {
        var model = 모델(기준일);
        var oldWeeks = model.Weeks;
        var date = new DateOnly(2026, differentMonth ? 3 : 2, 15);
        var changed = new List<string?>();
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        model.SelectDateCommand.Execute(date);

        Assert.Equal(date, model.SelectedDate);
        Assert.Equal(new DateOnly(date.Year, date.Month, 1), model.Month);
        if (differentMonth)
        {
            Assert.NotSame(oldWeeks, model.Weeks);
            Assert.Equal([nameof(model.SelectedDate), nameof(model.Month), nameof(model.Weeks)], changed);
        }
        else
        {
            Assert.Same(oldWeeks, model.Weeks);
            Assert.Equal([nameof(model.SelectedDate)], changed);
        }

        changed.Clear();
        model.SelectDateCommand.Execute(date);

        Assert.Empty(changed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 월_경계에서_이동_가능_상태와_양쪽_명령의_변경_알림을_갱신한다(bool minimum)
    {
        var model = 모델(기준일);
        var boundary = minimum ? DateOnly.MinValue : DateOnly.MaxValue;
        var previousStates = new List<bool>();
        var nextStates = new List<bool>();
        model.PreviousMonthCommand.CanExecuteChanged += (_, _) => previousStates.Add(model.PreviousMonthCommand.CanExecute(null));
        model.NextMonthCommand.CanExecuteChanged += (_, _) => nextStates.Add(model.NextMonthCommand.CanExecute(null));

        model.SelectDateCommand.Execute(boundary);
        model.SelectDateCommand.Execute(boundary);
        var returnCommand = minimum ? model.NextMonthCommand : model.PreviousMonthCommand;
        Assert.True(returnCommand.CanExecute(null));
        returnCommand.Execute(null);

        Assert.Equal([!minimum, true], previousStates);
        Assert.Equal([minimum, true], nextStates);
    }

    [Fact]
    public void 최대_날짜로_시작할_때_지원_범위_안의_일정으로_초기화한다()
    {
        var max = DateOnly.MaxValue;

        var model = 모델(max);

        Assert.Equal(max, model.Today);
        Assert.False(model.NextMonthCommand.CanExecute(null));
        Assert.Contains(model.Events, item => item.Title == "여행 짐 챙기기" && item.EndDate == max);
        Assert.DoesNotContain(model.Events, item => item.Title is "병원 예약" or "동네 산책" or "주말 장보기");
    }

    private static CalendarViewModel 모델(DateOnly today) => new(new MockCalendarEventService(), today);
}
