using System.Net;
using System.Text.Json;
using Bunit;
using HomeHubWeb.Features.Calendar.Services;
using HomeHubWeb.Features.Calendar.ViewModels;
using HomeHubWeb.Pages;
using HomeHubWeb.Tests.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HomeHubWeb.Tests.Components;

public sealed class CalendarEventTypeTests : BunitContext
{
    public CalendarEventTypeTests() => JSInterop.SetupVoid("homeHubCalendar.focus", _ => true).SetVoidResult();

    private const string TypesPath = "/api/event-types";
    private const string CalendarPath = "/api/calendar-events";
    private const string DefaultType = """{"id":81,"name":"일반","color":null,"isSystem":true}""";

    [Fact]
    public async Task 유형을_관리하고_수정과_삭제_후_캘린더를_갱신한다()
    {
        var calendarLoads = 0;
        var typeLoads = 0;
        var postCount = 0;
        string? customType = null;
        string? color = null;
        using var http = CreateClient(async (request, token) =>
        {
            switch (request.Method.Method, request.RequestUri!.AbsolutePath)
            {
                case ("GET", TypesPath):
                    typeLoads++;
                    return Reply(HttpStatusCode.OK, customType is null ? $"[{DefaultType}]" : $"[{DefaultType},{customType}]");
                case ("GET", CalendarPath):
                    calendarLoads++;
                    var typeId = color is null ? 81 : 42;
                    var typeName = color is null ? "일반" : "수정한 유형";
                    return Reply(HttpStatusCode.OK, $$"""
                        [
                            {"id":1,"title":"개별색","startDate":"2026-02-14","endDate":"2026-02-14","isAllDay":true,"color":"rose","eventTypeColor":{{JsonSerializer.Serialize(color)}}},
                            {"id":2,"title":"유형색","startDate":"2026-02-14","endDate":"2026-02-14","isAllDay":true,"eventTypeId":{{typeId}},"eventTypeName":"{{typeName}}","eventTypeColor":{{JsonSerializer.Serialize(color)}}}
                        ]
                        """);
                case ("POST", TypesPath):
                case ("PUT", TypesPath + "/42"):
                    using (var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token)))
                    {
                        var payload = body.RootElement;
                        Assert.Equal(2, payload.EnumerateObject().Count());
                        var name = payload.GetProperty("name").GetString();
                        color = payload.GetProperty("color").GetString();
                        if (request.Method == HttpMethod.Post && ++postCount == 1)
                            return Reply(HttpStatusCode.Conflict, "이미 사용 중인 일정 유형 이름입니다.");

                        customType = $$"""{"id":42,"name":{{JsonSerializer.Serialize(name)}},"color":{{JsonSerializer.Serialize(color)}},"isSystem":false}""";
                        return Reply(request.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.NoContent);
                    }
                case ("DELETE", TypesPath + "/42"):
                    customType = null;
                    color = null;
                    return Reply(HttpStatusCode.NoContent);
                default:
                    throw new InvalidOperationException($"Unexpected request {request.Method} {request.RequestUri}");
            }
        });
        var model = Register(http);
        var cut = Render<MonthCalendar>();
        void Click(string label) => cut.FindAll("dialog button").Single(button => button.TextContent.Trim() == label).Click();

        cut.FindAll("button").Single(button => button.TextContent.Trim() == "일정 유형 관리").Click();
        Assert.Contains("시스템 유형", cut.Find("dialog li").TextContent);
        Assert.Empty(cut.FindAll("dialog li button"));
        var system = Assert.Single(model.EventTypes);
        await cut.InvokeAsync(() => model.EditEventTypeCommand.Execute(system));
        await cut.InvokeAsync(() => model.ConfirmEventTypeDeleteCommand.Execute(system));
        Assert.Null(model.EventTypeDraft);
        Assert.Null(model.EventTypeToDelete);

        Click("신규 유형 추가");
        cut.Find("dialog form").Submit();
        Assert.Contains("이름을 입력하세요", cut.Find(".validation-message").TextContent);
        cut.Find("input[maxlength='100']").Change(new string('가', 101));
        cut.Find("dialog form").Submit();
        Assert.Contains("100자", cut.Find(".validation-message").TextContent);
        cut.Find("input[maxlength='100']").Change("사용자 유형");
        cut.Find("input[maxlength='20']").Change("#123456");
        cut.Find("dialog form").Submit();
        Assert.Contains("이미 사용 중인", cut.Find("[role=alert]").TextContent);
        Assert.Equal("사용자 유형", cut.Find("input[maxlength='100']").GetAttribute("value"));
        Assert.Equal("#123456", cut.Find("input[maxlength='20']").GetAttribute("value"));
        cut.Find("dialog form").Submit();
        Assert.Contains("사용자 유형", cut.FindAll("dialog li")[1].TextContent);
        Assert.Contains("#123456", cut.FindAll("dialog li")[1].TextContent);
        Assert.Equal(1, calendarLoads);

        Click("수정");
        Assert.Equal("사용자 유형", cut.Find("input[maxlength='100']").GetAttribute("value"));
        cut.Find("input[maxlength='100']").Change("수정한 유형");
        cut.Find("input[type=color]").Input("#446688");
        cut.Find("dialog form").Submit();
        Assert.Equal(2, calendarLoads);
        var chips = cut.FindAll(".event-chip");
        Assert.Contains("rose", chips[0].ClassList);
        Assert.DoesNotContain("#446688", chips[0].GetAttribute("style"));
        Assert.Contains("--event-dot:#446688", chips[1].GetAttribute("style"));
        Assert.Equal("유형색", chips[1].TextContent.Trim());
        Assert.Contains("2026년 2월 14일, 수정한 유형, 유형색", chips[1].GetAttribute("aria-label"));

        Click("삭제");
        Assert.Contains("일반 유형으로 변경됩니다.", cut.Find(".confirmation").TextContent);
        Assert.Equal(2, calendarLoads);
        Click("삭제 확인");
        Assert.Equal(3, calendarLoads);
        Assert.Equal(4, typeLoads);
        Assert.Single(cut.FindAll("dialog li"));
        Assert.Contains("sage", cut.FindAll(".event-chip")[1].ClassList);
        Assert.Equal(81, model.Weeks.SelectMany(week => week.Segments).Last().Event.EventTypeId);
    }

    [Fact]
    public void 유형_조회에_실패하면_입력을_유지하며_다시_조회할_수_있다()
    {
        var typeLoads = 0;
        using var http = CreateClient((request, _) => Task.FromResult(request.RequestUri!.AbsolutePath switch
        {
            CalendarPath when request.Method == HttpMethod.Get => Reply(HttpStatusCode.OK, "[]"),
            TypesPath when ++typeLoads == 1 => Reply(HttpStatusCode.ServiceUnavailable),
            TypesPath => Reply(HttpStatusCode.OK, $"[{DefaultType}]"),
            _ => throw new InvalidOperationException($"Unexpected request {request.Method}")
        }));
        Register(http);
        var cut = Render<MonthCalendar>();
        cut.FindAll("button").Single(button => button.TextContent.Trim() == "일정 추가").Click();

        Assert.Contains("일정 유형을 불러오지 못했습니다", cut.Find("[role=alert]").TextContent);
        Assert.True(cut.Find("button[type=submit]").HasAttribute("disabled"));
        cut.Find("input[maxlength]").Change("보존할 제목");
        cut.FindAll("button").Single(button => button.TextContent.Trim() == "일정 유형 다시 불러오기").Click();
        Assert.Equal("보존할 제목", cut.Find("input[maxlength]").GetAttribute("value"));
        Assert.Equal("81", cut.Find("option[selected]").GetAttribute("value"));
        Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
    }

    private CalendarViewModel Register(HttpClient http)
    {
        var model = new CalendarViewModel(new CalendarApiService(http), new EventTypeApiService(http), new ScheduleImportApiService(http), new DateOnly(2026, 2, 14));
        Services.AddSingleton(model);
        return model;
    }

    private static HttpClient CreateClient(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) =>
        new(new CalendarHttpHandler(send)) { BaseAddress = new Uri("https://calendar.example/api/") };

    private static HttpResponseMessage Reply(HttpStatusCode status, string? body = null) =>
        new(status) { Content = body is null ? null : new StringContent(body) };
}
