using System.Text;

namespace EventManagement.Application.Services;

public class ReportService(
    IEventRepository events,
    IBookingRepository bookings,
    IIdentityService identity,
    TimeProvider clock) : IReportService
{
    public async Task<DashboardDto> GetDashboardAsync(Actor actor, CancellationToken ct = default)
    {
        RequireManager(actor);
        var now = clock.GetUtcNow().UtcDateTime;
        var all = await events.ListAllWithStatsAsync(actor.IsAdmin ? null : actor.UserId, ct);
        var rows = all.Select(Mappings.ToReportRow).ToList();

        var published = rows.Where(r => (r.Status is EventStatus.Published or EventStatus.Completed) && r.Capacity > 0).ToList();
        var avgFill = published.Count == 0 ? 0 : Math.Round(published.Average(r => r.FillRatePercent), 1);

        var byCategory = rows.GroupBy(r => r.Category)
            .Select(g => new CategoryStat(g.Key, g.Count(), g.Sum(r => r.Confirmed)))
            .OrderByDescending(c => c.Confirmed).ToList();

        var top = rows.OrderByDescending(r => r.Confirmed).ThenBy(r => r.StartUtc).Take(5).ToList();
        int? users = actor.IsAdmin ? await identity.CountUsersAsync(ct) : null;

        return new DashboardDto(
            TotalEvents: rows.Count,
            DraftEvents: rows.Count(r => r.Status == EventStatus.Draft),
            PublishedEvents: rows.Count(r => r.Status == EventStatus.Published),
            CancelledEvents: rows.Count(r => r.Status == EventStatus.Cancelled),
            CompletedEvents: rows.Count(r => r.Status == EventStatus.Completed),
            UpcomingEvents: rows.Count(r => r.Status == EventStatus.Published && r.StartUtc > now),
            TotalConfirmed: rows.Sum(r => r.Confirmed),
            TotalWaitlisted: rows.Sum(r => r.Waitlisted),
            TotalCancelledBookings: rows.Sum(r => r.Cancelled),
            TotalCheckedIn: rows.Sum(r => r.CheckedIn),
            AverageFillRatePercent: avgFill,
            TotalUsers: users,
            ByCategory: byCategory,
            TopEvents: top);
    }

    public async Task<IReadOnlyList<EventReportRow>> GetEventReportAsync(Actor actor, CancellationToken ct = default)
    {
        RequireManager(actor);
        var all = await events.ListAllWithStatsAsync(actor.IsAdmin ? null : actor.UserId, ct);
        return all.Select(Mappings.ToReportRow).OrderByDescending(r => r.StartUtc).ToList();
    }

    public async Task<AttendanceReportDto> GetAttendanceAsync(Guid eventId, Actor actor, CancellationToken ct = default)
    {
        RequireManager(actor);
        var stats = await events.GetWithStatsAsync(eventId, ct) ?? throw new NotFoundException("Event not found.");
        if (!actor.Manages(stats.Event)) throw new ForbiddenException("You can only view reports for events that you organise.");

        var participants = await LoadParticipantsAsync(eventId, ct);
        return new AttendanceReportDto(Mappings.ToReportRow(stats), participants);
    }

    public async Task<string> ExportParticipantsCsvAsync(Guid eventId, Actor actor, CancellationToken ct = default)
    {
        var report = await GetAttendanceAsync(eventId, actor, ct);
        var sb = new StringBuilder();
        sb.AppendLine("Name,Email,Status,Booked (UTC),Checked in (UTC)");
        foreach (var p in report.Participants)
        {
            sb.AppendLine(string.Join(',',
                Csv(p.FullName), Csv(p.Email), Csv(p.Status.ToString()),
                Csv(p.BookedUtc.ToString("yyyy-MM-dd HH:mm")),
                Csv(p.CheckedInUtc?.ToString("yyyy-MM-dd HH:mm") ?? "")));
        }
        return sb.ToString();
    }

    private async Task<IReadOnlyList<ParticipantDto>> LoadParticipantsAsync(Guid eventId, CancellationToken ct)
    {
        var list = await bookings.ListForEventAsync(eventId, ct);
        var users = await identity.GetUsersAsync(list.Select(b => b.UserId).Distinct(), ct);
        return list.OrderBy(b => b.CreatedUtc).Select(b =>
        {
            users.TryGetValue(b.UserId, out var u);
            return new ParticipantDto(b.Id, b.UserId, u?.FullName ?? "(deleted user)", u?.Email ?? "", b.Status, b.CreatedUtc, b.CheckedInUtc);
        }).ToList();
    }

    private static void RequireManager(Actor actor)
    {
        if (!actor.CanManageEvents) throw new ForbiddenException("Reports are available to organisers and admins only.");
    }

    /// <summary>CSV-escapes a value and neutralises spreadsheet formula injection.</summary>
    private static string Csv(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
