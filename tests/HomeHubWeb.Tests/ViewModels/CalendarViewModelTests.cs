using HomeHubWeb.Features.Calendar.Models;
using HomeHubWeb.Features.Calendar.Services;
using HomeHubWeb.Features.Calendar.ViewModels;

namespace HomeHubWeb.Tests.ViewModels;

public sealed class CalendarViewModelTests
{
    private static readonly HttpClient Http = new();
    private static readonly DateOnly 기준일 = new(2026, 2, 10);

    [Fact]
    public async Task 초기_선택일과_표시_월은_현재_날짜를_따른다()
    {
        var model = await 모델(기준일);

        Assert.Equal(기준일, model.Today);
        Assert.Equal(기준일, model.SelectedDate);
        Assert.Equal(new DateOnly(2026, 2, 1), model.Month);
        Assert.Equal(4, model.Weeks.Count);
        Assert.Contains(model.Weeks.SelectMany(week => week.Segments).Select(segment => segment.Event), item => item.Title == "택배 수령" && item.StartDate == 기준일);
    }

    [Theory]
    [InlineData(2026, 1, false, 2025, 12)]
    [InlineData(2025, 12, true, 2026, 1)]
    public async Task 월_이동은_대상_월의_첫날을_선택하고_주차를_갱신한다(
        int year, int month, bool next, int expectedYear, int expectedMonth)
    {
        var model = await 모델(new DateOnly(year, month, 15));
        var oldWeeks = model.Weeks;
        var command = next ? model.NextMonthCommand : model.PreviousMonthCommand;
        var expected = new DateOnly(expectedYear, expectedMonth, 1);

        Assert.True(command.CanExecute(null));
        await command.ExecuteAsync(null);

        Assert.Equal(expected, model.Month);
        Assert.Equal(expected, model.SelectedDate);
        Assert.NotSame(oldWeeks, model.Weeks);
        Assert.Equal(expected.DayNumber - (int)expected.DayOfWeek, model.Weeks[0].Sunday);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task 날짜_선택은_표시_월이_달라질_때만_주차를_갱신한다(bool differentMonth)
    {
        var model = await 모델(기준일);
        var oldWeeks = model.Weeks;
        var date = new DateOnly(2026, differentMonth ? 3 : 2, 15);
        var changed = new List<string?>();
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        await model.SelectDateCommand.ExecuteAsync(date);

        Assert.Equal(date, model.SelectedDate);
        Assert.Equal(new DateOnly(date.Year, date.Month, 1), model.Month);
        if (differentMonth)
        {
            Assert.NotSame(oldWeeks, model.Weeks);
            Assert.Contains(nameof(model.SelectedDate), changed);
            Assert.Contains(nameof(model.Month), changed);
            Assert.Contains(nameof(model.Weeks), changed);
        }
        else
        {
            Assert.Same(oldWeeks, model.Weeks);
            Assert.Equal([nameof(model.SelectedDate)], changed);
        }

        changed.Clear();
        await model.SelectDateCommand.ExecuteAsync(date);

        Assert.Empty(changed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task 월_경계에서_이동_가능_상태를_갱신한다(bool minimum)
    {
        var model = await 모델(기준일);
        var boundary = minimum ? DateOnly.MinValue : DateOnly.MaxValue;
        await model.SelectDateCommand.ExecuteAsync(boundary);

        Assert.Equal(!minimum, model.PreviousMonthCommand.CanExecute(null));
        Assert.Equal(minimum, model.NextMonthCommand.CanExecute(null));

        var returnCommand = minimum ? model.NextMonthCommand : model.PreviousMonthCommand;
        await returnCommand.ExecuteAsync(null);

        Assert.True(model.PreviousMonthCommand.CanExecute(null));
        Assert.True(model.NextMonthCommand.CanExecute(null));
    }

    [Fact]
    public async Task 최대_날짜로_시작할_때_지원_범위_안의_일정으로_초기화한다()
    {
        var max = DateOnly.MaxValue;

        var model = await 모델(max);

        Assert.Equal(max, model.Today);
        Assert.False(model.NextMonthCommand.CanExecute(null));
        Assert.Contains(model.Weeks.SelectMany(week => week.Segments).Select(segment => segment.Event), item => item.Title == "여행 짐 챙기기" && item.EndDate == max);
        Assert.DoesNotContain(model.Weeks.SelectMany(week => week.Segments).Select(segment => segment.Event), item => item.Title is "병원 예약" or "동네 산책" or "주말 장보기");
    }

    [Fact]
    public async Task 표시_범위_밖인_다음_달의_내일_일정도_가져온다()
    {
        var saturday = new DateOnly(2026, 1, 31);
        var model = await 모델(saturday);

        Assert.Equal(new DateOnly(2026, 1, 1), model.Month);
        Assert.Equal(saturday, model.UpcomingEventsDate);
        Assert.Contains(model.TodayEvents, item => item.Title == "택배 수령");
        Assert.Contains(model.TomorrowEvents, item => item.Title == "병원 예약");
    }

    [Fact]
    public async Task 연속_월_이동에서_늦게_완료된_이전_요청은_화면을_덮어쓰지_않는다()
    {
        var service = new PendingEventService();
        var model = new CalendarViewModel(service, new EventTypeApiService(Http), new ScheduleImportApiService(Http), 기준일);
        var initial = model.InitializeAsync();
        var march = model.NextMonthCommand.ExecuteAsync(null);
        var april = model.NextMonthCommand.ExecuteAsync(null);

        var canceled = service.Requests.Where(request => request.Token.IsCancellationRequested).ToArray();
        Assert.Equal(3, canceled.Length);
        Assert.True(model.IsLoading);
        Assert.Empty(model.Weeks.SelectMany(week => week.Segments));

        var overlap = new DateOnly(2026, 4, 1);
        var active = service.Requests.Where(request => !request.Token.IsCancellationRequested).ToArray();
        Assert.Equal(2, active.Length);
        var tomorrow = 기준일.AddDays(1);
        Assert.Single(active, request => request.Start == 기준일 && request.End == tomorrow)
            .Response.SetResult([new("오늘 일정", 기준일, 기준일, null, null),
                new("내일 일정", tomorrow, tomorrow, null, null)]);
        Assert.Single(active, request => request.Start < overlap && request.End > overlap)
            .Response.SetResult([new("최신 일정", overlap, overlap, null, null)]);
        await april;
        foreach (var request in canceled.Skip(1))
            request.Response.SetResult([new("이전 일정", 기준일, 기준일, null, null)]);
        canceled[0].Response.SetException(new HttpRequestException("오래된 요청 실패"));
        await Task.WhenAll(initial, march);

        Assert.Equal(overlap, model.Month);
        Assert.Equal("최신 일정", Assert.Single(model.Weeks.SelectMany(week => week.Segments)).Event.Title);
        Assert.Equal("오늘 일정", Assert.Single(model.TodayEvents).Title);
        Assert.Equal("내일 일정", Assert.Single(model.TomorrowEvents).Title);
        Assert.False(model.IsLoading);
        Assert.Null(model.LoadError);
    }

    private sealed class PendingEventService : ICalendarEventService
    {
        public Task<CalendarEventDetails> GetEventAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task CreateEventAsync(CalendarEventInput input, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task UpdateEventAsync(long id, CalendarEventInput input, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task DeleteEventAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();

        public List<(DateOnly Start, DateOnly End, CancellationToken Token,
            TaskCompletionSource<IReadOnlyList<CalendarEventModel>> Response)> Requests { get; } = [];

        public Task<IReadOnlyList<CalendarEventModel>> GetEventsAsync(
            DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
        {
            var response = new TaskCompletionSource<IReadOnlyList<CalendarEventModel>>(TaskCreationOptions.RunContinuationsAsynchronously);
            Requests.Add((startDate, endDate, cancellationToken, response));
            return response.Task;
        }
    }

    private static async Task<CalendarViewModel> 모델(DateOnly today)
    {
        var model = new CalendarViewModel(new MockCalendarEventService(today), new EventTypeApiService(Http), new ScheduleImportApiService(Http), today);
        await model.InitializeAsync();
        return model;
    }
}
