namespace EventManagement.Application.Services;

internal static class Mappings
{
    public static EventDto ToDto(EventWithStats s, IReadOnlyDictionary<string, UserDto>? organisers = null)
    {
        var e = s.Event;
        string? organiserName = null;
        if (organisers is not null && organisers.TryGetValue(e.OrganiserId, out var u)) organiserName = u.FullName;

        return new EventDto(e.Id, e.Title, e.Description, e.Category, e.Venue, e.StartUtc, e.EndUtc, e.Capacity,
            e.Status, e.OrganiserId, organiserName, s.Confirmed, s.Waitlisted,
            Math.Max(0, e.Capacity - s.Confirmed), e.CreatedUtc);
    }

    public static BookingDto ToDto(Booking b, Event ev) =>
        new(b.Id, b.EventId, ev.Title, ev.StartUtc, ev.Venue, ev.Status, b.Status, b.CreatedUtc, b.CancelledUtc, b.CheckedInUtc);

    public static EventReportRow ToReportRow(EventWithStats s)
    {
        var e = s.Event;
        var fill = e.Capacity > 0 ? Math.Round(s.Confirmed * 100.0 / e.Capacity, 1) : 0;
        var attendance = s.Confirmed > 0 ? Math.Round(s.CheckedIn * 100.0 / s.Confirmed, 1) : 0;
        return new EventReportRow(e.Id, e.Title, e.Category, e.Status, e.StartUtc, e.Capacity,
            s.Confirmed, s.Waitlisted, s.Cancelled, s.CheckedIn, fill, attendance);
    }
}
