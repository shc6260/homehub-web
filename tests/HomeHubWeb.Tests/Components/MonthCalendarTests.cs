using Bunit;
using HomeHubWeb.Features.Calendar.Services;
using HomeHubWeb.Features.Calendar.ViewModels;
using HomeHubWeb.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace HomeHubWeb.Tests.Components;

public sealed class MonthCalendarTests : BunitContext
{
    private static readonly HttpClient Http = new();
    private readonly CalendarViewModel model;

    public MonthCalendarTests()
    {
        model = new CalendarViewModel(new MockCalendarEventService(new DateOnly(2026, 2, 10)), new EventTypeApiService(Http), new ScheduleImportApiService(Http), new DateOnly(2026, 2, 10));
        Services.AddSingleton(model);
    }

    [Fact]
    public void 초기_화면은_표시_월과_오늘의_날짜를_보여준다()
    {
        var cut = Render<MonthCalendar>();

        Assert.Equal("2026년 2월", cut.Find("h2").TextContent);
        var today = cut.Find("[aria-current='date']");
        Assert.Equal("2026년 2월 10일 화요일", today.GetAttribute("aria-label"));
        Assert.Equal("true", today.GetAttribute("aria-pressed"));
        Assert.Empty(cut.FindAll(".date-agenda"));
        Assert.Contains("택배 수령", cut.Find(".today-agenda").TextContent);
        Assert.Contains("병원 예약", cut.Find(".tomorrow-agenda").TextContent);
    }

    [Fact]
    public void 다음_달과_이전_달_버튼이_표시_월을_갱신한다()
    {
        var cut = Render<MonthCalendar>();

        cut.Find("button[aria-label='다음 달']").Click();
        Assert.Equal("2026년 3월", cut.Find("h2").TextContent);
        Assert.Contains("택배 수령", cut.Find(".today-agenda").TextContent);
        Assert.Contains("병원 예약", cut.Find(".tomorrow-agenda").TextContent);
        Assert.Empty(cut.FindAll(".date-agenda"));

        cut.Find("button[aria-label='이전 달']").Click();
        Assert.Equal("2026년 2월", cut.Find("h2").TextContent);
    }

    [Fact]
    public void 날짜_버튼을_누르면_선택_상태가_새_날짜로_옮겨간다()
    {
        var cut = Render<MonthCalendar>();
        const string target = "[aria-label='2026년 2월 11일 수요일']";

        cut.Find(target).Click();

        Assert.Equal("true", cut.Find(target).GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("[aria-current='date']").GetAttribute("aria-pressed"));
        Assert.Equal(new DateOnly(2026, 2, 11), model.SelectedDate);
        Assert.Contains("병원 예약", cut.Find(".date-agenda").TextContent);
        Assert.Contains("택배 수령", cut.Find(".today-agenda").TextContent);
    }

    [Fact]
    public void 날짜_상세를_닫으면_오늘로_돌아오고_오늘은_상세를_열지_않는다()
    {
        JSInterop.SetupVoid("homeHubCalendar.focus", "calendar-today-date").SetVoidResult();
        var cut = Render<MonthCalendar>();

        cut.Find("button[aria-label='다음 달']").Click();
        cut.Find("[aria-label='2026년 3월 2일 월요일']").Click();
        Assert.Contains("선택한 날짜에 일정이 없어요.", cut.Find(".date-agenda").TextContent);
        cut.Find("button[aria-label='선택한 날짜 일정 닫기']").Click();

        Assert.Equal("2026년 2월", cut.Find("h2").TextContent);
        Assert.Equal("true", cut.Find("[aria-current='date']").GetAttribute("aria-pressed"));
        cut.Find("[aria-current='date']").Click();
        Assert.Empty(cut.FindAll(".date-agenda"));
        Assert.Contains("택배 수령", cut.Find(".today-agenda").TextContent);
    }

    [Fact]
    public void 목업_일정이_표시되고_주를_넘는_일정에_그리드_배치가_적용된다()
    {
        var cut = Render<MonthCalendar>();

        var chips = cut.FindAll(".event-chip");

        Assert.Contains(chips, chip => chip.TextContent.Contains("택배 수령"));
        Assert.Contains(cut.FindAll(".chip-time"), time => time.TextContent == "15:00–16:00");
        var tripSegments = chips.Where(chip => chip.TextContent.Trim() == "가족 여행");
        Assert.Equal(["grid-column:7 / span 1; grid-row:2", "grid-column:1 / span 2; grid-row:2"],
            tripSegments.Select(chip => chip.GetAttribute("style")));
    }

    [Fact]
    public async Task 이동할_수_없는_월에서는_해당_버튼이_비활성화된다()
    {
        var cut = Render<MonthCalendar>();

        await cut.InvokeAsync(() => model.SelectDateCommand.ExecuteAsync(DateOnly.MinValue));

        Assert.True(cut.Find("button[aria-label='이전 달']").HasAttribute("disabled"));
        Assert.False(cut.Find("button[aria-label='다음 달']").HasAttribute("disabled"));
    }
}
