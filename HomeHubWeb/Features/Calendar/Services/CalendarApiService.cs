using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using HomeHubWeb.Features.Calendar.Models;

namespace HomeHubWeb.Features.Calendar.Services;

public sealed class CalendarApiService(HttpClient httpClient) : ICalendarEventService
{
    private const string EventsPath = "calendar-events";

    public async Task<IReadOnlyList<CalendarEventModel>> GetEventsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var url = FormattableString.Invariant(
            $"{EventsPath}?startDate={startDate:yyyy-MM-dd}&endDate={endDate:yyyy-MM-dd}");
        var events = await httpClient.GetFromJsonAsync(
            url, CalendarApiJsonContext.Default.CalendarEventDetailsArray, cancellationToken)
            ?? throw new JsonException("Expected a calendar event array.");

        return events.Select(item => new CalendarEventModel(
            item.Title, item.StartDate, item.EndDate, item.Color,
            item.IsAllDay ? null : item.StartTime) {
                Id = item.Id,
                EndTime = item.IsAllDay ? null : item.EndTime,
                EventTypeId = item.EventTypeId,
                EventTypeName = item.EventTypeName,
                EventTypeColor = item.EventTypeColor
            }).ToArray();
    }

    public async Task<CalendarEventDetails> GetEventAsync(long id, CancellationToken cancellationToken) =>
        await httpClient.GetFromJsonAsync(EventPath(id),
            CalendarApiJsonContext.Default.CalendarEventDetails, cancellationToken)
        ?? throw new JsonException("Expected a calendar event.");

    public async Task CreateEventAsync(CalendarEventInput input, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PostAsJsonAsync(
            EventsPath, input, CalendarApiJsonContext.Default.CalendarEventInput, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task UpdateEventAsync(long id, CalendarEventInput input, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PutAsJsonAsync(
            EventPath(id), input, CalendarApiJsonContext.Default.CalendarEventInput, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteEventAsync(long id, CancellationToken cancellationToken)
    {
        using var response = await httpClient.DeleteAsync(EventPath(id), cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private static string EventPath(long id) => FormattableString.Invariant($"{EventsPath}/{id}");
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(CalendarEventDetails[]))]
[JsonSerializable(typeof(CalendarEventDetails))]
[JsonSerializable(typeof(CalendarEventInput))]
[JsonSerializable(typeof(EventTypeModel[]))]
[JsonSerializable(typeof(EventTypeInput))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(ScheduleExtraction))]
[JsonSerializable(typeof(ImportSource[]))]
[JsonSerializable(typeof(ScheduleImportRequest))]
[JsonSerializable(typeof(ApplyScheduleImportRequest))]
[JsonSerializable(typeof(ScheduleImportPreview))]
[JsonSerializable(typeof(ScheduleImportResult))]
internal sealed partial class CalendarApiJsonContext : JsonSerializerContext;
