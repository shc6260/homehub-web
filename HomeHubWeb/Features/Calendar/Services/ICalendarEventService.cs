using HomeHubWeb.Features.Calendar.Models;

namespace HomeHubWeb.Features.Calendar.Services;

public interface ICalendarEventService
{
    // Both ends of the requested range are inclusive.
    Task<IReadOnlyList<CalendarEventModel>> GetEventsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
}
