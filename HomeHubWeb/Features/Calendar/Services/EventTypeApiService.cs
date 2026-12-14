using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HomeHubWeb.Features.Calendar.Models;

namespace HomeHubWeb.Features.Calendar.Services;

public sealed class EventTypeApiService(HttpClient httpClient)
{
    private const string TypesPath = "api/event-types";

    public async Task<IReadOnlyList<EventTypeModel>> GetEventTypesAsync(CancellationToken token) =>
        await httpClient.GetFromJsonAsync(
            TypesPath, CalendarApiJsonContext.Default.EventTypeModelArray, token)
        ?? throw new JsonException("Expected an event type array.");

    public async Task CreateEventTypeAsync(EventTypeInput input, CancellationToken token)
    {
        using var response = await httpClient.PostAsJsonAsync(
            TypesPath, input, CalendarApiJsonContext.Default.EventTypeInput, token);
        await EnsureSuccessAsync(response, token);
    }

    public async Task UpdateEventTypeAsync(long id, EventTypeInput input, CancellationToken token)
    {
        using var response = await httpClient.PutAsJsonAsync(
            TypePath(id), input, CalendarApiJsonContext.Default.EventTypeInput, token);
        await EnsureSuccessAsync(response, token);
    }

    public async Task DeleteEventTypeAsync(long id, CancellationToken token)
    {
        using var response = await httpClient.DeleteAsync(TypePath(id), token);
        await EnsureSuccessAsync(response, token);
    }

    private static string TypePath(long id) => FormattableString.Invariant($"{TypesPath}/{id}");

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken token)
    {
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict)
        {
            var body = await response.Content.ReadAsStringAsync(token);
            string? message = response.Content.Headers.ContentType?.MediaType == "text/plain" ? body : null;
            try
            {
                if (response.Content.Headers.ContentType?.MediaType == "application/json")
                    message = JsonSerializer.Deserialize(body, CalendarApiJsonContext.Default.String);
            }
            catch (JsonException)
            {
                // Fall back to the operation's error message for non-string JSON responses.
            }

            if (!string.IsNullOrWhiteSpace(message))
                throw new EventTypeApiException(message, response.StatusCode);
        }

        response.EnsureSuccessStatusCode();
    }
}

internal sealed class EventTypeApiException(string message, HttpStatusCode statusCode)
    : HttpRequestException(message, null, statusCode);
