using HomeHubWeb.Features.Calendar.Models;

namespace HomeHubWeb.Features.Calendar.Services;

public interface ICalendarEventService
{
    // Both ends of the requested range are inclusive.
    Task<IReadOnlyList<CalendarEventModel>> GetEventsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
    Task<CalendarEventDetails> GetEventAsync(long id, CancellationToken cancellationToken);
    Task CreateEventAsync(CalendarEventInput input, CancellationToken cancellationToken);
    Task UpdateEventAsync(long id, CalendarEventInput input, CancellationToken cancellationToken);
    Task DeleteEventAsync(long id, CancellationToken cancellationToken);
}
