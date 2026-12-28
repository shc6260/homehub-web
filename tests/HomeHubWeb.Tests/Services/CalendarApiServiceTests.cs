using System.Globalization;
using System.Net;
using HomeHubWeb.Features.Calendar.Models;
using HomeHubWeb.Features.Calendar.Services;
using HomeHubWeb.Features.Calendar.ViewModels;

namespace HomeHubWeb.Tests.Services;

public sealed class CalendarApiServiceTests
{
    [Fact]
    public async Task 표시_주_전체를_조회하고_같은_달의_날짜_선택은_재조회하지_않는다()
    {
        var requests = new List<Uri>();
        using var http = new HttpClient(new CalendarHttpHandler((request, _) =>
        {
            requests.Add(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent("[]") });
        })) { BaseAddress = new Uri("https://calendar.example/api/") };
        var model = new CalendarViewModel(new CalendarApiService(http), new EventTypeApiService(http), new ScheduleImportApiService(http), new DateOnly(2026, 2, 10));
        await model.InitializeAsync();
        await model.SelectDateCommand.ExecuteAsync(new DateOnly(2026, 2, 28));
        await model.NextMonthCommand.ExecuteAsync(null);
        await model.SelectDateCommand.ExecuteAsync(new DateOnly(2026, 4, 1));

        Assert.Equal([
            "https://calendar.example/api/calendar-events?startDate=2026-02-01&endDate=2026-02-28",
            "https://calendar.example/api/calendar-events?startDate=2026-03-01&endDate=2026-04-04",
            "https://calendar.example/api/calendar-events?startDate=2026-03-29&endDate=2026-05-02"
        ], requests.Select(uri => uri.AbsoluteUri));
        Assert.Null(model.LoadError);
        Assert.All(model.Weeks, week => Assert.Empty(week.Segments));
    }

    [Fact]
    public async Task 시간_종일_여러_날_일정을_화면_모델로_매핑한다()
    {
        const string json = """
            [
              {"id":1,"title":"여행","startDate":"2026-02-28","endDate":"2026-03-02","isAllDay":true,"startTime":"09:30:00","color":null},
              {"id":2,"title":"예약","startDate":"2026-03-02","endDate":"2026-03-02","isAllDay":false,"startTime":"13:45:12.123456","endTime":"14:45:00","color":"#3B82F6"}
            ]
            """;
        using var http = new HttpClient(new CalendarHttpHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) })))
        {
            BaseAddress = new Uri("https://calendar.example/api/")
        };

        var events = await new CalendarApiService(http).GetEventsAsync(
            new DateOnly(2026, 3, 1), new DateOnly(2026, 4, 4), CancellationToken.None);

        Assert.Collection(events,
            trip => Assert.Equal(new CalendarEventModel("여행", new(2026, 2, 28), new(2026, 3, 2), null, null) { Id = 1 }, trip),
            appointment => Assert.Equal(new CalendarEventModel("예약", new(2026, 3, 2), new(2026, 3, 2), "#3B82F6",
                TimeOnly.Parse("13:45:12.123456", CultureInfo.InvariantCulture)) { Id = 2, EndTime = new(14, 45) }, appointment));
    }
}

internal sealed class CalendarHttpHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        send(request, cancellationToken);
}
