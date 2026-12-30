using System.Net;
using System.Text.Json;
using Bunit;
using HomeHubWeb.Features.Calendar.Services;
using HomeHubWeb.Features.Calendar.ViewModels;
using HomeHubWeb.Pages;
using HomeHubWeb.Tests.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace HomeHubWeb.Tests.Components;

public sealed class CalendarCrudTests : BunitContext
{
    public CalendarCrudTests() => JSInterop.SetupVoid("homeHubCalendar.focus", _ => true).SetVoidResult();

    private const string TypesPath = "/api/event-types";
    private const string Types = """
        [{"id":5,"name":"집안일","isSystem":false},{"id":713,"name":"일반","isSystem":true}]
        """;

    [Fact]
    public void 등록한_여러_주_일정을_같은_ID로_조회하고_수정_삭제한다()
    {
        const string eventPath = "/api/calendar-events/42";
        const string listPath = "/api/calendar-events";
        var requests = new List<(string Method, string Path)>();
        string? stored = null;
        var deleteAttempts = 0;

        using var http = new HttpClient(new CalendarHttpHandler(async (request, token) =>
        {
            var method = request.Method.Method;
            var path = request.RequestUri!.AbsolutePath;
            requests.Add((method, path));

            switch (method, path)
            {
                case ("GET", TypesPath):
                    return Json(Types);
                case ("GET", listPath):
                    return Json($"[{stored}]");
                case ("GET", eventPath):
                    return Json(stored!);
                case ("POST", listPath):
                case ("PUT", eventPath):
                    var body = await request.Content!.ReadAsStringAsync(token);
                    using (var document = JsonDocument.Parse(body))
                    {
                        var payload = document.RootElement;
                        Assert.Equal(5, payload.GetProperty("eventTypeId").GetInt64());
                        Assert.Equal("2026-02-14", payload.GetProperty("startDate").GetString());
                        Assert.Equal("2026-02-16", payload.GetProperty("endDate").GetString());
                        Assert.Equal("#3B82F6", payload.GetProperty("color").GetString());
                        Assert.True(payload.GetProperty("isAllDay").GetBoolean());
                        Assert.Equal(JsonValueKind.Null, payload.GetProperty("startTime").ValueKind);
                        Assert.Equal(JsonValueKind.Null, payload.GetProperty("endTime").ValueKind);
                    }

                    stored = "{\"id\":42," + body[1..];
                    return new HttpResponseMessage(method == "POST" ? HttpStatusCode.Created : HttpStatusCode.NoContent);
                case ("DELETE", eventPath):
                    if (++deleteAttempts == 1)
                        return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

                    stored = null;
                    return new HttpResponseMessage(HttpStatusCode.NoContent);
                default:
                    throw new InvalidOperationException($"Unexpected {method} {path}");
            }
        })) { BaseAddress = new Uri("https://calendar.example/api/") };
        Services.AddSingleton(new CalendarViewModel(new CalendarApiService(http), new EventTypeApiService(http), new ScheduleImportApiService(http), new DateOnly(2026, 2, 14)));

        var cut = Render<MonthCalendar>();
        void Click(string label) => cut.FindAll("button").Single(button => button.TextContent.Trim() == label).Click();

        Click("일정 추가");
        Assert.NotNull(cut.Find("[role=dialog][aria-modal=true][aria-labelledby='calendar-event-heading'] form"));
        Assert.Equal("일정 추가", cut.Find("#calendar-event-heading").TextContent);
        Assert.True(cut.Find(".calendar").HasAttribute("inert"));
        Assert.Equal("713", cut.Find("option[selected]").GetAttribute("value"));
        cut.Find("select").Change("5");
        Assert.All(cut.FindAll("input[type=date]"), date => Assert.Equal("2026-02-14", date.GetAttribute("value")));
        Assert.Empty(cut.FindAll("input[type=time]"));
        cut.Find("input[maxlength]").Change("가족 여행");
        cut.Find("textarea").Change("여행 설명");
        cut.FindAll("input[type=date]")[1].Change("2026-02-16");
        cut.Find("input[placeholder]").Change("#3B82F6");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".event-chip").Count));
        Assert.Empty(cut.FindAll("form"));

        cut.FindAll(".event-chip")[0].Click();
        Assert.Contains("여행 설명", cut.Find("[role=dialog][aria-modal=true] dl").TextContent);
        Click("수정");
        Assert.Equal("5", cut.Find("option[selected]").GetAttribute("value"));
        Assert.Equal("가족 여행", cut.Find("input[maxlength]").GetAttribute("value"));
        cut.Find("input[maxlength]").Change("취소할 변경");
        cut.Find(".event-panel").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.Contains("가족 여행", cut.Find("[role=dialog][aria-modal=true] dl").TextContent);
        Assert.All(cut.FindAll(".chip-title"), chip => Assert.Equal("가족 여행", chip.TextContent.Trim()));
        cut.Find(".event-panel").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.Empty(cut.FindAll(".event-panel"));

        cut.FindAll(".event-chip")[1].Click();
        Click("수정");
        cut.Find("input[maxlength]").Change("수정한 여행");
        cut.Find("form").Submit();
        cut.WaitForAssertion(() => Assert.Equal("수정한 여행", cut.Find(".chip-title").TextContent));
        Assert.Empty(cut.FindAll("form, dl"));

        cut.Find(".event-chip").Click();
        Click("삭제");
        Assert.DoesNotContain(requests, request => request.Method == "DELETE");
        Click("삭제 확인");
        Assert.Contains("삭제하지 못했습니다", cut.Find("[role=alert]").TextContent);
        Assert.Contains("수정한 여행", cut.Find("[role=dialog][aria-modal=true] dl").TextContent);
        Click("삭제 확인");
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".event-panel, .event-chip")));
        Assert.Equal(
            [("GET", listPath), ("GET", TypesPath), ("POST", listPath), ("GET", listPath), ("GET", eventPath),
             ("GET", TypesPath), ("GET", eventPath), ("GET", TypesPath), ("PUT", eventPath), ("GET", listPath), ("GET", eventPath),
             ("DELETE", eventPath), ("DELETE", eventPath), ("GET", listPath)],
            requests);
    }

    [Fact]
    public void 시간_지정_일정의_입력을_검증하고_서버_오류_시_편집값을_유지한다()
    {
        var postCount = 0;
        using var http = new HttpClient(new CalendarHttpHandler(async (request, token) =>
        {
            if (request.Method == HttpMethod.Get)
                return Json(request.RequestUri!.AbsolutePath == TypesPath ? Types : "[]");

            Assert.Equal(HttpMethod.Post, request.Method);
            postCount++;
            using var document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            var payload = document.RootElement;
            Assert.Equal("22:00:00", payload.GetProperty("startTime").GetString());
            Assert.Equal("08:00:00", payload.GetProperty("endTime").GetString());
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        })) { BaseAddress = new Uri("https://calendar.example/api/") };
        Services.AddSingleton(new CalendarViewModel(new CalendarApiService(http), new EventTypeApiService(http), new ScheduleImportApiService(http), new DateOnly(2026, 2, 14)));

        var cut = Render<MonthCalendar>();
        cut.FindAll("button").Single(button => button.TextContent.Trim() == "일정 추가").Click();
        cut.Find("form").Submit();
        Assert.Contains("제목을 입력하세요", cut.Find(".validation-message").TextContent);

        cut.Find("input[maxlength]").Change("야간 일정");
        cut.Find("input[type=checkbox]").Change(false);
        cut.Find("form").Submit();
        Assert.Equal(2, cut.FindAll(".validation-message").Count);
        cut.FindAll("input[type=time]")[0].Change("22:00");
        cut.FindAll("input[type=time]")[1].Change("08:00");
        cut.Find("form").Submit();
        Assert.Contains("종료 시간은 시작 시간보다 늦어야", cut.Find(".validation-message").TextContent);
        Assert.Equal(0, postCount);

        cut.FindAll("input[type=date]")[1].Change("2026-02-15");
        cut.Find("form").Submit();
        cut.WaitForAssertion(() => Assert.Contains("입력 내용을 확인하세요", cut.Find("[role=alert]").TextContent));
        Assert.Equal(1, postCount);
        Assert.Equal("야간 일정", cut.Find("input[maxlength]").GetAttribute("value"));
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body)
    };
}
