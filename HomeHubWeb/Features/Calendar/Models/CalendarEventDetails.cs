namespace HomeHubWeb.Features.Calendar.Models;

public sealed record CalendarEventDetails(
    long Id, string Title, string? Description, DateOnly StartDate, DateOnly EndDate,
    TimeOnly? StartTime, TimeOnly? EndTime, bool IsAllDay, string? Color);

public sealed record CalendarEventInput(
    string Title, string? Description, DateOnly StartDate, DateOnly EndDate,
    TimeOnly? StartTime, TimeOnly? EndTime, bool IsAllDay, string? Color);
