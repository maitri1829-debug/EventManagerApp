namespace EventManagement.Application.DTOs;

public record CategoryStat(EventCategory Category, int Events, int Confirmed);

public record EventReportRow(
    Guid EventId, string Title, EventCategory Category, EventStatus Status, DateTime StartUtc,
    int Capacity, int Confirmed, int Waitlisted, int Cancelled, int CheckedIn,
    double FillRatePercent, double AttendanceRatePercent);

public record DashboardDto(
    int TotalEvents, int DraftEvents, int PublishedEvents, int CancelledEvents, int CompletedEvents, int UpcomingEvents,
    int TotalConfirmed, int TotalWaitlisted, int TotalCancelledBookings, int TotalCheckedIn,
    double AverageFillRatePercent, int? TotalUsers,
    IReadOnlyList<CategoryStat> ByCategory, IReadOnlyList<EventReportRow> TopEvents);

public record AttendanceReportDto(EventReportRow Summary, IReadOnlyList<ParticipantDto> Participants);
