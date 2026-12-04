using EventManagement.Infrastructure.Persistence;

namespace EventManagement.Infrastructure.Repositories;

public class BookingRepository(AppDbContext db) : IBookingRepository
{
    public Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.Bookings.Include(b => b.Event).FirstOrDefaultAsync(b => b.Id == id, ct);

    public Task<Booking?> GetActiveAsync(Guid eventId, string userId, CancellationToken ct = default)
        => db.Bookings.FirstOrDefaultAsync(b => b.EventId == eventId && b.UserId == userId && b.Status != BookingStatus.Cancelled, ct);

    public Task<int> CountAsync(Guid eventId, BookingStatus status, CancellationToken ct = default)
        => db.Bookings.CountAsync(b => b.EventId == eventId && b.Status == status, ct);

    public Task<bool> AnyForEventAsync(Guid eventId, CancellationToken ct = default)
        => db.Bookings.AnyAsync(b => b.EventId == eventId, ct);

    public async Task<IReadOnlyList<Booking>> ListForUserAsync(string userId, CancellationToken ct = default)
        => await db.Bookings.AsNoTracking().Include(b => b.Event).Where(b => b.UserId == userId).ToListAsync(ct);

    public async Task<IReadOnlyList<Booking>> ListForEventAsync(Guid eventId, CancellationToken ct = default)
        => await db.Bookings.AsNoTracking().Where(b => b.EventId == eventId).ToListAsync(ct);

    public async Task<IReadOnlyList<Booking>> ListActiveForEventAsync(Guid eventId, CancellationToken ct = default)
        => await db.Bookings.Where(b => b.EventId == eventId && b.Status != BookingStatus.Cancelled).ToListAsync(ct);

    public async Task<IReadOnlyList<Booking>> ListWaitlistedAsync(Guid eventId, int take, CancellationToken ct = default)
        => await db.Bookings.Where(b => b.EventId == eventId && b.Status == BookingStatus.Waitlisted)
            .OrderBy(b => b.CreatedUtc).Take(take).ToListAsync(ct);

    public async Task<IReadOnlyList<Booking>> ListDueForReminderAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default)
        => await db.Bookings.Include(b => b.Event)
            .Where(b => b.Status == BookingStatus.Confirmed
                        && b.ReminderSentUtc == null
                        && b.Event.Status == EventStatus.Published
                        && b.Event.StartUtc > fromUtc && b.Event.StartUtc <= toUtc)
            .ToListAsync(ct);

    public async Task AddAsync(Booking booking, CancellationToken ct = default) => await db.Bookings.AddAsync(booking, ct);
}
