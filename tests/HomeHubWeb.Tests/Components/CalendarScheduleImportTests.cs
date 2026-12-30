using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bunit;
using HomeHubWeb.Features.Calendar.Services;
using HomeHubWeb.Features.Calendar.ViewModels;
using HomeHubWeb.Pages;
using HomeHubWeb.Tests.Services;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace HomeHubWeb.Tests.Components;

public sealed class CalendarScheduleImportTests : BunitContext
{
    private const string Extraction = "/api/ai/schedule-extraction";
    private const string Calendar = "/api/calendar-events";
    private const string Sources = "/api/import-sources";
    private const string Preview = "/api/schedule-imports/preview";
    private const string Apply = "/api/schedule-imports/apply";
    private const string Work = """{"month":12,"day":15,"dayOfWeek":"Tuesday","startTime":"09:00","endTime":"18:00","workStatus":"WORK"}""";
    private const string Off = """{"month":12,"day":16,"dayOfWeek":"Wednesday","attendanceCode":"휴가","workStatus":"OFF"}""";
    private const string Uncertain = """{"month":12,"day":17,"dayOfWeek":"Thursday","startTime":"09:00","workStatus":"UNCERTAIN"}""";
    private const string Counts = """{"inserted":1,"updated":0,"deleted":1,"unchanged":0,"skipped":0,"conflicts":0,"none":0}""";
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aBkYAAAAASUVORK5CYII=");

    [Fact]
    public void 분석_미리보기_재비교_최종반영을_거치고_목록을_갱신한다()
    {
        var calendarLoads = 0;
        var sourceLoads = 0;
        var requests = new List<JsonObject>();
        var applies = 0;
        using var http = CreateClient(async (request, token) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            switch (path)
            {
                case Calendar:
                    calendarLoads++;
                    return Json("[]");
                case Sources:
                    sourceLoads++;
                    return Json("""[{"id":51,"name":"내 근무표"},{"id":52,"name":"배우자 근무표"}]""");
                case Extraction:
                    Assert.Equal(HttpMethod.Post, request.Method);
                    var multipart = Assert.IsAssignableFrom<MultipartFormDataContent>(request.Content);
                    var file = Assert.Single(multipart);
                    Assert.Equal("image", file.Headers.ContentDisposition!.Name!.Trim('"'));
                    Assert.Equal("image/png", file.Headers.ContentType!.MediaType);
                    Assert.Equal(Png, await file.ReadAsByteArrayAsync(token));
                    return Json($$"""{"status":"SUCCESS","warnings":[],"schedules":[{{Work}},{{Off}}]}""");
                case Preview:
                    var payload = JsonNode.Parse(await request.Content!.ReadAsStringAsync(token))!.AsObject();
                    requests.Add(payload);
                    var rows = payload["schedules"]!.AsArray();
                    Assert.Equal(2, rows.Count);
                    Assert.Equal(72, payload["eventTypeId"]!.GetValue<long>());
                    Assert.Equal("OFF", rows[0]!["workStatus"]!.GetValue<string>());
                    Assert.Null(rows[0]!["startTime"]);
                    Assert.Equal("2027-01-02", rows[1]!["date"]!.GetValue<string>());
                    Assert.Equal("22:00", rows[1]!["startTime"]!.GetValue<string>());
                    Assert.Equal("06:00", rows[1]!["endTime"]!.GetValue<string>());
                    var source = payload["importSourceName"]!.GetValue<string>();
                    return Json(Plan(source, rows, requests.Count));
                case Apply:
                    applies++;
                    var apply = JsonNode.Parse(await request.Content!.ReadAsStringAsync(token))!.AsObject();
                    Assert.Equal("token-2", apply["previewToken"]!.GetValue<string>());
                    apply.Remove("previewToken");
                    Assert.True(JsonNode.DeepEquals(requests[1], apply));
                    return Json($$"""{"importSource":{"id":82,"name":"가족 근무표"},"createdImportSource":true,"counts":{{Counts}}}""");
                default:
                    return Options(path);
            }
        });

        var page = Open(http);
        Upload(page);
        var thumbnail = page.Find("dialog img");
        Assert.StartsWith("data:image/png;base64,", thumbnail.GetAttribute("src"));
        Assert.Equal("160", thumbnail.GetAttribute("width"));
        Assert.Equal("96", thumbnail.GetAttribute("height"));
        Click(page, "분석 시작");
        Assert.Equal(thumbnail.GetAttribute("src"), page.Find(".original-image img").GetAttribute("src"));
        page.Find("[aria-label='12/15 근무 상태']").Change("OFF");
        Assert.False(page.Find("[aria-label='12/15 반영']").HasAttribute("checked"));
        page.Find("[aria-label='12/15 근무 상태']").Change("WORK");
        page.Find("[aria-label='12/15 반영']").Change(true);
        page.Find("dialog .settings select").Change("72");
        page.Find("button[aria-label='반영 대상 목록']").Click();
        Assert.Equal(2, page.FindAll("[role=option]").Count);
        page.Find("#schedule-import-source").Input("내 ");
        Assert.Equal("내 근무표", page.Find("[role=option]").TextContent);
        page.Find("[role=option]").Click();
        Assert.Equal("내 근무표", page.Find("#schedule-import-source").GetAttribute("value"));
        Assert.Equal("false", page.Find("#schedule-import-source").GetAttribute("aria-expanded"));
        Assert.Contains("기존 반영 대상", page.Find("dialog").TextContent);
        page.Find("[aria-label='12/15 날짜']").Change("2027-01-02");
        page.Find("[aria-label='12/15 일정 제목']").Input("야간 근무");
        page.Find("[aria-label='12/15 시작 시간']").Change("22:00");
        page.Find("[aria-label='12/15 종료 시간']").Change("06:00");

        Click(page, "미리보기");
        Assert.Contains("기존 휴무일 일정", page.Find("table").TextContent);
        Assert.Contains("종료일 2027-01-03", page.Find("table").TextContent);
        Assert.Contains("기존 일정 삭제 1건", page.Find(".summary").TextContent);
        page.Find("#schedule-import-source").Input("  가족 근무표  ");
        Assert.Empty(page.FindAll("[role=option]"));
        Assert.Contains("신규 반영 대상", page.Find("dialog").TextContent);
        Assert.True(Button(page, "최종 반영").HasAttribute("disabled"));
        Click(page, "미리보기");
        Assert.Equal("내 근무표", requests[0]["importSourceName"]!.GetValue<string>());
        Assert.Equal("가족 근무표", requests[1]["importSourceName"]!.GetValue<string>());
        Assert.Equal(0, applies);
        Click(page, "이미지 다시 선택");
        Assert.Contains("검토 내용을 버릴까요?", page.Find("#discard-import-heading").TextContent);
        Click(page, "계속 검토");
        Assert.Equal("22:00", page.Find("[aria-label='12/15 시작 시간']").GetAttribute("value"));
        Assert.False(Button(page, "최종 반영").HasAttribute("disabled"));
        Click(page, "최종 반영");
        page.Find("dialog").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.Empty(page.FindAll("#discard-import-heading, #schedule-import-confirm"));
        Click(page, "최종 반영");
        Assert.Contains("신규 일정 1건", page.Find(".confirmation").TextContent);
        Assert.Equal(0, applies);
        Click(page, "반영 확인");
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("dialog")));
        Assert.Equal(1, applies);
        Assert.Equal(2, calendarLoads);
        Assert.Equal(2, sourceLoads);
        Assert.Contains("일정을 반영했습니다", page.Find("[role=status]").TextContent);
    }

    [Fact]
    public void 검토_내용은_폐기를_확인한_뒤에만_지워진다()
    {
        using var http = CreateClient((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            return Task.FromResult(path == Extraction
                ? Json($$"""{"status":"SUCCESS","warnings":[],"schedules":[{{Work}}]}""")
                : Options(path));
        });

        var page = Open(http);
        Upload(page);
        Click(page, "분석 시작");
        page.Find("[aria-label='12/15 일정 제목']").Input("수정한 근무");
        Click(page, "닫기");
        page.Find("dialog").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.Equal("수정한 근무", page.Find("[aria-label='12/15 일정 제목']").GetAttribute("value"));

        Click(page, "이미지 다시 선택");
        Click(page, "버리고 이미지 다시 선택");
        Assert.NotNull(page.Find("input[type=file]"));
        Assert.Empty(page.FindAll("dialog table, dialog img"));

        Upload(page);
        Click(page, "분석 시작");
        Click(page, "취소");
        Click(page, "버리고 닫기");
        Assert.Empty(page.FindAll("dialog"));
    }

    [Fact]
    public void 부분_실패를_제외하고_명시적_확인_후_충돌과_저장_오류를_처리한다()
    {
        var previews = 0;
        var applies = 0;
        using var http = CreateClient(async (request, token) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == Extraction)
                return Json($$"""
                    {"status":"PARTIAL","errorCode":"MISSING_INFORMATION","errorMessage":"종료 시간 누락",
                    "warnings":["17일 원본 확인"],"schedules":[{{Work}},{{Off}},{{Uncertain}}]}
                    """);
            if (path == Preview)
            {
                var payload = JsonNode.Parse(await request.Content!.ReadAsStringAsync(token))!;
                var rows = payload["schedules"]!.AsArray();
                previews++;
                if (previews == 1)
                {
                    Assert.Equal(2, rows.Count);
                    Assert.DoesNotContain(rows, row => row!["date"]!.GetValue<string>() == "2026-12-17");
                    return Json("""{"importSourceName":"내 근무표","rows":[],"counts":{"conflicts":1},"previewToken":null}""");
                }

                var confirmed = Assert.Single(rows, row => row!["date"]!.GetValue<string>() == "2026-12-17");
                Assert.Equal("WORK", confirmed!["workStatus"]!.GetValue<string>());
                Assert.Equal("19:00", confirmed["endTime"]!.GetValue<string>());
                return Json($$"""{"importSourceName":"내 근무표","rows":[],"counts":{{Counts}},"previewToken":"token"}""");
            }
            if (path == Apply)
            {
                applies++;
                return applies == 1
                    ? Json("""{"title":"저장 서비스 오류"}""", HttpStatusCode.ServiceUnavailable)
                    : Json("""{"title":"반영 미리보기를 다시 확인해 주세요.","code":"PREVIEW_REQUIRED"}""", HttpStatusCode.Conflict);
            }

            return Options(path);
        });

        var page = Open(http);
        Upload(page);
        Click(page, "분석 시작");
        Assert.Contains("종료 시간 누락", page.Find("dialog").TextContent);
        Assert.Contains("17일 원본 확인", page.Find("dialog").TextContent);
        Assert.True(page.Find(".uncertain input[type=checkbox]").HasAttribute("disabled"));
        SetSettings(page, "내 근무표");
        Click(page, "미리보기");
        Assert.Contains("충돌 1건", page.Find(".summary").TextContent);
        Assert.True(Button(page, "최종 반영").HasAttribute("disabled"));

        page.Find("[aria-label='12/17 근무 상태']").Change("WORK");
        Assert.False(page.Find("[aria-label='12/17 반영']").HasAttribute("checked"));
        page.Find("[aria-label='12/17 종료 시간']").Change("19:00");
        page.Find("[aria-label='12/17 반영']").Change(true);
        Click(page, "미리보기");
        Click(page, "최종 반영");
        Click(page, "반영 확인");
        Assert.Contains("저장 서비스 오류", page.Find("dialog").TextContent);
        Assert.Equal("19:00", page.Find("[aria-label='12/17 종료 시간']").GetAttribute("value"));
        Assert.True(page.Find("[aria-label='12/17 반영']").HasAttribute("checked"));

        Click(page, "최종 반영");
        Click(page, "반영 확인");
        Assert.Contains("다시 비교해 주세요", page.Find("dialog").TextContent);
        Assert.True(Button(page, "최종 반영").HasAttribute("disabled"));
        Assert.Equal("19:00", page.Find("[aria-label='12/17 종료 시간']").GetAttribute("value"));
    }

    [Fact]
    public void 잘못된_파일과_분석_실패와_HTTP_타임아웃을_구분한다()
    {
        var analyses = 0;
        using var http = CreateClient((request, _) => Task.FromResult(request.RequestUri!.AbsolutePath switch
        {
            Extraction when ++analyses == 1 => Json("""
                {"status":"FAILED","errorCode":"INCOMPLETE_IMAGE","errorMessage":"이미지 일부가 잘렸습니다.","warnings":[],"schedules":[]}
                """),
            Extraction => Json("""{"title":"분석 서비스 시간 초과"}""", HttpStatusCode.GatewayTimeout),
            var path => Options(path)
        }));
        var page = Open(http);
        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("invalid", "work.txt", contentType: "text/plain"));
        Assert.Contains("정지 WebP", page.Find("[role=alert]").TextContent);
        Assert.True(Button(page, "분석 시작").HasAttribute("disabled"));
        Assert.Equal(0, analyses);

        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(Png, "work.png", contentType: "application/octet-stream"));
        Click(page, "분석 시작");
        Assert.Contains("이미지 분석 실패", page.Find("dialog").TextContent);
        Assert.Contains("이미지 일부가 잘렸습니다", page.Find("dialog").TextContent);
        Assert.Contains("근무표 전체가 포함된", page.Find("dialog").TextContent);
        Assert.Empty(page.FindAll(".schedule-list"));
        Click(page, "분석 시작");
        Assert.Contains("이미지 분석 요청에 실패했습니다", page.Find("[role=alert]").TextContent);
        Assert.Contains("요청 시간이 초과되었습니다", page.Find("[role=alert]").TextContent);
        Click(page, "이미지 제거");
        Assert.Empty(page.FindAll("dialog img"));
    }

    [Fact]
    public async Task 이전_미리보기_응답이_최신_편집을_덮어쓰지_않는다()
    {
        var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var previews = 0;
        using var http = CreateClient((request, _) => request.RequestUri!.AbsolutePath switch
        {
            Extraction => Task.FromResult(Json($$"""{"status":"SUCCESS","warnings":[],"schedules":[{{Work}}]}""")),
            Preview when ++previews == 1 => pending.Task,
            Preview => Task.FromResult(Json($$"""{"importSourceName":"최신 근무표","rows":[],"counts":{{Counts}},"previewToken":"latest"}""")),
            var path => Task.FromResult(Options(path))
        });
        var page = Open(http);
        Upload(page);
        Click(page, "분석 시작");
        SetSettings(page, "내 근무표");
        var model = Services.GetRequiredService<CalendarViewModel>();
        Task? previous = null;
        await page.InvokeAsync(() => { previous = model.CompareScheduleImportCommand.ExecuteAsync(null); });
        Assert.Equal(ScheduleImportOperation.Comparing, model.ImportOperation);
        page.Find("#schedule-import-source").Input("최신 근무표");
        Click(page, "미리보기");
        pending.SetResult(Json($$"""{"importSourceName":"내 근무표","rows":[],"counts":{{Counts}},"previewToken":"stale"}"""));
        await previous!;
        Assert.Equal("latest", model.ImportPreview!.PreviewToken);
    }

    [Fact]
    public async Task 분석_취소와_팝업_종료_후_늦은_응답을_무시한다()
    {
        var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var http = CreateClient((request, _) => request.RequestUri!.AbsolutePath == Extraction
            ? pending.Task
            : Task.FromResult(Options(request.RequestUri.AbsolutePath)));
        var page = Open(http);
        Upload(page);
        var model = Services.GetRequiredService<CalendarViewModel>();
        Task? analysis = null;
        await page.InvokeAsync(() => { analysis = model.AnalyzeImportImageCommand.ExecuteAsync(null); });

        Assert.Equal(ScheduleImportOperation.Analyzing, model.ImportOperation);
        Assert.True(Button(page, "분석 시작").HasAttribute("disabled"));
        Click(page, "분석 취소");
        Assert.NotNull(model.ImportImage);
        Assert.Null(model.ImportOperation);
        Click(page, "닫기");
        Assert.Null(model.ImportImage);
        pending.SetResult(Json($$"""{"status":"SUCCESS","warnings":[],"schedules":[{{Work}}]}"""));
        await analysis!;
        Assert.Null(model.Extraction);
        Assert.Empty(model.ImportSchedules);
    }

    private IRenderedComponent<MonthCalendar> Open(HttpClient http)
    {
        JSInterop.SetupVoid("homeHubCalendar.focus", _ => true).SetVoidResult();
        JSInterop.SetupModule("./js/schedule-import.js").SetupVoid("connectImages", _ => true).SetVoidResult();
        Services.AddSingleton(new CalendarViewModel(new CalendarApiService(http), new EventTypeApiService(http),
            new ScheduleImportApiService(http), new DateOnly(2026, 12, 15)));
        var page = Render<MonthCalendar>();
        page.FindAll("button").Single(button => button.TextContent.Trim() == "근무표 이미지 등록").Click();
        return page;
    }

    private static void Upload(IRenderedComponent<MonthCalendar> page) =>
        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(Png, "work.png", contentType: "image/png"));

    private static AngleSharp.Dom.IElement Button(IRenderedComponent<MonthCalendar> page, string label) =>
        page.FindAll("dialog button").Single(button => button.TextContent.Trim() == label);

    private static void Click(IRenderedComponent<MonthCalendar> page, string label) => Button(page, label).Click();

    private static void SetSettings(IRenderedComponent<MonthCalendar> page, string source)
    {
        page.Find("dialog .settings select").Change("72");
        page.Find("#schedule-import-source").Input(source);
    }

    private static string Plan(string source, JsonArray rows, int number) => $$"""
        {"importSourceId":{{(source == "내 근무표" ? "51" : "null")}},"importSourceName":"{{source}}",
        "willCreateImportSource":{{(source != "내 근무표" ? "true" : "false")}},
        "rows":[
          {"date":"2026-12-16","existingSchedules":[{"title":"기존 휴무일 일정","startDate":"2026-12-16","endDate":"2026-12-16","isAllDay":true}],
           "proposedSchedule":{{rows[0]!.ToJsonString()}},"action":"DELETE"},
          {"date":"2027-01-02","existingSchedules":[],"proposedSchedule":{{rows[1]!.ToJsonString()}},"proposedEndDate":"2027-01-03","action":"INSERT"}
        ],"counts":{{Counts}},"previewToken":"token-{{number}}"}
        """;

    private static HttpResponseMessage Options(string path) => path switch
    {
        Calendar => Json("[]"),
        Sources => Json("""[{"id":51,"name":"내 근무표"}]"""),
        "/api/event-types" => Json("""[{"id":72,"name":"근무","isSystem":false}]"""),
        _ => throw new InvalidOperationException($"Unexpected request {path}")
    };

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    private static HttpClient CreateClient(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) =>
        new(new CalendarHttpHandler(send)) { BaseAddress = new Uri("https://calendar.example/api/") };
}
