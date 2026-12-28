namespace HomeHubWeb.Features.Calendar.Models;

public sealed record CalendarEventModel(
    string Title,
    DateOnly StartDate,
    DateOnly EndDate,
    string? Color,
    TimeOnly? StartTime)
{
    public TimeOnly? EndTime { get; init; }
    public long Id { get; init; }
    public long? EventTypeId { get; init; }
    public string? EventTypeName { get; init; }
    public string? EventTypeColor { get; init; }

    public string? DisplayColor => string.IsNullOrWhiteSpace(Color) ? EventTypeColor : Color;
}
