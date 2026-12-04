using EventManagement.Infrastructure.Persistence;

namespace EventManagement.Infrastructure.Repositories;

public class EventRepository(AppDbContext db) : IEventRepository
{
    private sealed class Row
    {
        public Event Event { get; set; } = null!;
        public int Confirmed { get; set; }
        public int Waitlisted { get; set; }
        public int Cancelled { get; set; }
        public int CheckedIn { get; set; }
    }

    private static IQueryable<Row> WithStats(IQueryable<Event> q) =>
        q.Select(e => new Row
        {
            Event = e,
            Confirmed = e.Bookings.Count(b => b.Status == BookingStatus.Confirmed),
            Waitlisted = e.Bookings.Count(b => b.Status == BookingStatus.Waitlisted),
            Cancelled = e.Bookings.Count(b => b.Status == BookingStatus.Cancelled),
            CheckedIn = e.Bookings.Count(b => b.CheckedInUtc != null)
        });

    private static EventWithStats Map(Row r) => new(r.Event, r.Confirmed, r.Waitlisted, r.Cancelled, r.CheckedIn);

    public Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.Events.FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<EventWithStats?> GetWithStatsAsync(Guid id, CancellationToken ct = default)
    {
        var row = await WithStats(db.Events.AsNoTracking().Where(e => e.Id == id)).FirstOrDefaultAsync(ct);
        return row is null ? null : Map(row);
    }

    public async Task<PagedResult<EventWithStats>> SearchAsync(EventFilter f, CancellationToken ct = default)
    {
        var q = db.Events.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(e => e.Title.Contains(s) || e.Venue.Contains(s) || e.Description.Contains(s));
        }
        if (f.Category is { } category) q = q.Where(e => e.Category == category);
        if (f.Status is { } status) q = q.Where(e => e.Status == status);
        if (f.OrganiserId is { } organiser) q = q.Where(e => e.OrganiserId == organiser);
        if (f.UpcomingOnly) { var now = f.NowUtc; q = q.Where(e => e.EndUtc >= now); }

        var total = await q.CountAsync(ct);
        var rows = await WithStats(q.OrderBy(e => e.StartUtc).Skip((f.Page - 1) * f.PageSize).Take(f.PageSize)).ToListAsync(ct);

        return new PagedResult<EventWithStats>(rows.Select(Map).ToList(), total, f.Page, f.PageSize);
    }

    public async Task<IReadOnlyList<EventWithStats>> ListAllWithStatsAsync(string? organiserId, CancellationToken ct = default)
    {
        var q = db.Events.AsNoTracking().AsQueryable();
        if (organiserId is not null) q = q.Where(e => e.OrganiserId == organiserId);
        var rows = await WithStats(q).ToListAsync(ct);
        return rows.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<Event>> ListEndedPublishedAsync(DateTime nowUtc, CancellationToken ct = default)
        => await db.Events.Where(e => e.Status == EventStatus.Published && e.EndUtc <= nowUtc).ToListAsync(ct);

    public async Task AddAsync(Event ev, CancellationToken ct = default) => await db.Events.AddAsync(ev, ct);

    public void Remove(Event ev) => db.Events.Remove(ev);
}
