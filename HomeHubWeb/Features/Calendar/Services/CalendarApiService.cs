using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using HomeHubWeb.Features.Calendar.Models;

namespace HomeHubWeb.Features.Calendar.Services;

public sealed class CalendarApiService(HttpClient httpClient) : ICalendarEventService
{
    public async Task<IReadOnlyList<CalendarEventModel>> GetEventsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var url = FormattableString.Invariant(
            $"api/calendar-events?startDate={startDate:yyyy-MM-dd}&endDate={endDate:yyyy-MM-dd}");
        var events = await httpClient.GetFromJsonAsync(
            url, CalendarApiJsonContext.Default.CalendarEventDtoArray, cancellationToken)
            ?? throw new JsonException("Expected a calendar event array.");

        return events.Select(item => new CalendarEventModel(
            item.Title, item.StartDate, item.EndDate, item.Color,
            item.IsAllDay ? null : item.StartTime)).ToArray();
    }
}

internal sealed record CalendarEventDto(string Title, DateOnly StartDate, DateOnly EndDate, TimeOnly? StartTime, bool IsAllDay, string? Color);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(CalendarEventDto[]))]
internal sealed partial class CalendarApiJsonContext : JsonSerializerContext;
