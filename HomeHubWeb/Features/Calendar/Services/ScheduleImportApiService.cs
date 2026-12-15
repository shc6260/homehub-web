using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using HomeHubWeb.Features.Calendar.Models;

namespace HomeHubWeb.Features.Calendar.Services;

public sealed class ScheduleImportApiService(HttpClient httpClient)
{
    public async Task<ScheduleExtraction> ExtractAsync(ScheduleImage image, CancellationToken token)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(image.Bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(image.MediaType);
        form.Add(file, "image", image.Name);
        using var response = await httpClient.PostAsync("api/ai/schedule-extraction", form, token);
        return await ReadAsync(response, CalendarApiJsonContext.Default.ScheduleExtraction, token);
    }

    public async Task<ImportSource[]> GetSourcesAsync(CancellationToken token)
    {
        using var response = await httpClient.GetAsync("api/import-sources", token);
        return await ReadAsync(response, CalendarApiJsonContext.Default.ImportSourceArray, token);
    }

    public async Task<ScheduleImportPreview> PreviewAsync(ScheduleImportRequest request, CancellationToken token)
    {
        using var response = await httpClient.PostAsJsonAsync("api/schedule-imports/preview", request,
            CalendarApiJsonContext.Default.ScheduleImportRequest, token);
        return await ReadAsync(response, CalendarApiJsonContext.Default.ScheduleImportPreview, token);
    }

    public async Task<ScheduleImportResult> ApplyAsync(ApplyScheduleImportRequest request, CancellationToken token)
    {
        using var response = await httpClient.PostAsJsonAsync("api/schedule-imports/apply", request,
            CalendarApiJsonContext.Default.ApplyScheduleImportRequest, token);
        return await ReadAsync(response, CalendarApiJsonContext.Default.ScheduleImportResult, token);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, JsonTypeInfo<T> type, CancellationToken token)
    {
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(token);
            string? message = response.Content.Headers.ContentType?.MediaType == "text/plain" ? body : null;
            try
            {
                if (response.Content.Headers.ContentType?.MediaType is "application/json" or "application/problem+json")
                {
                    using var document = JsonDocument.Parse(body);
                    var root = document.RootElement;
                    if (root.ValueKind == JsonValueKind.String)
                        message = root.GetString();
                    else if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("title", out var title) &&
                             title.ValueKind == JsonValueKind.String)
                        message = title.GetString();
                }
            }
            catch (JsonException)
            {
                // Use the operation-specific fallback when the error body is malformed.
            }

            throw new ScheduleImportApiException(message, response.StatusCode);
        }

        return await response.Content.ReadFromJsonAsync(type, token) ?? throw new JsonException("Expected a schedule import response.");
    }
}

internal sealed class ScheduleImportApiException(string? serverMessage, HttpStatusCode statusCode)
    : HttpRequestException(serverMessage, null, statusCode)
{
    public string? ServerMessage { get; } = serverMessage;
}
