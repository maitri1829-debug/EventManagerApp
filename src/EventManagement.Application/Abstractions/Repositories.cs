namespace EventManagement.Application.Abstractions;

/// <summary>An event together with its booking counters (computed in the database).</summary>
public record EventWithStats(Event Event, int Confirmed, int Waitlisted, int Cancelled, int CheckedIn);

public record EventFilter(string? Search, EventCategory? Category, EventStatus? Status, string? OrganiserId,
                          bool UpcomingOnly, DateTime NowUtc, int Page, int PageSize);

public interface IEventRepository
{
    /// <summary>Tracked entity, for modification.</summary>
    Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<EventWithStats?> GetWithStatsAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<EventWithStats>> SearchAsync(EventFilter filter, CancellationToken ct = default);
    Task<IReadOnlyList<EventWithStats>> ListAllWithStatsAsync(string? organiserId, CancellationToken ct = default);
    /// <summary>Tracked published events whose end time has passed.</summary>
    Task<IReadOnlyList<Event>> ListEndedPublishedAsync(DateTime nowUtc, CancellationToken ct = default);
    Task AddAsync(Event ev, CancellationToken ct = default);
    void Remove(Event ev);
}

public interface IBookingRepository
{
    /// <summary>Tracked booking including its event.</summary>
    Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Booking?> GetActiveAsync(Guid eventId, string userId, CancellationToken ct = default);
    Task<int> CountAsync(Guid eventId, BookingStatus status, CancellationToken ct = default);
    Task<bool> AnyForEventAsync(Guid eventId, CancellationToken ct = default);
    Task<IReadOnlyList<Booking>> ListForUserAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<Booking>> ListForEventAsync(Guid eventId, CancellationToken ct = default);
    /// <summary>Tracked non-cancelled bookings of an event.</summary>
    Task<IReadOnlyList<Booking>> ListActiveForEventAsync(Guid eventId, CancellationToken ct = default);
    /// <summary>Tracked waitlisted bookings, oldest first.</summary>
    Task<IReadOnlyList<Booking>> ListWaitlistedAsync(Guid eventId, int take, CancellationToken ct = default);
    /// <summary>Tracked confirmed bookings (with event) of published events starting in the window, reminder not yet sent.</summary>
    Task<IReadOnlyList<Booking>> ListDueForReminderAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
    Task AddAsync(Booking booking, CancellationToken ct = default);
}

public interface IUnitOfWork
{
    /// <exception cref="ConcurrencyConflictException">Optimistic concurrency / unique index violation.</exception>
    Task SaveChangesAsync(CancellationToken ct = default);
    /// <summary>Discards tracked state; used before retrying after a conflict.</summary>
    void Reset();
}
