using System.Net;
using Bunit;
using HomeHubWeb.Features.Calendar.Services;
using HomeHubWeb.Features.Calendar.ViewModels;
using HomeHubWeb.Pages;
using HomeHubWeb.Tests.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HomeHubWeb.Tests.Components;

public sealed class CalendarApiComponentTests : BunitContext
{
    [Fact]
    public async Task 조회_중_로딩을_표시하고_실패_후_같은_범위를_재시도한다()
    {
        var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        Uri? firstUrl = null;
        using var http = new HttpClient(new CalendarHttpHandler((request, _) =>
        {
            if (firstUrl is null)
            {
                firstUrl = request.RequestUri;
                return pending.Task;
            }

            Assert.Equal(firstUrl, request.RequestUri);
            return Task.FromResult(new HttpResponseMessage
            {
                Content = new StringContent("""
                    [{"title":"API 가족 여행","startDate":"2026-02-14","endDate":"2026-02-16","isAllDay":true,"color":"#3B82F6"}]
                    """)
            });
        })) { BaseAddress = new Uri("https://calendar.example/api/") };
        Services.AddSingleton(new CalendarViewModel(new CalendarApiService(http), new EventTypeApiService(http), new ScheduleImportApiService(http), new DateOnly(2026, 2, 10)));
        var cut = Render<MonthCalendar>();

        Assert.Contains("불러오는 중", cut.Find("[role=status]").TextContent);
        pending.SetResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("불러오지 못했습니다", cut.Find("[role=alert]").TextContent);
            Assert.Empty(cut.FindAll("[role=status], .event-chip"));
        });

        await cut.FindAll("button").Single(button => button.TextContent == "다시 시도").ClickAsync(new());

        Assert.Empty(cut.FindAll("[role=alert], [role=status]"));
        var chips = cut.FindAll(".event-chip");
        Assert.Equal(2, chips.Count);
        Assert.All(chips, chip => Assert.Equal("API 가족 여행", chip.TextContent.Trim()));
        Assert.Contains("span 2", chips[1].GetAttribute("style"));
        Assert.Contains("--event-dot:#3B82F6", chips[1].GetAttribute("style"));
        Assert.All(chips, chip => Assert.Contains("--event-bg:#DCE9FD", chip.GetAttribute("style")));
    }
}
