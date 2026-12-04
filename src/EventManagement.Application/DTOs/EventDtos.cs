using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs;

public class EventRequest
{
    [Required, StringLength(200)] public string Title { get; set; } = "";
    [StringLength(4000)] public string Description { get; set; } = "";
    public EventCategory Category { get; set; }
    [Required, StringLength(200)] public string Venue { get; set; } = "";
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    [Range(1, 100000)] public int Capacity { get; set; }
}

public class EventSearchRequest
{
    public string? Search { get; set; }
    public EventCategory? Category { get; set; }
    public EventStatus? Status { get; set; }
    /// <summary>Organisers: show only my events (all statuses).</summary>
    public bool Mine { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
}

public record EventDto(
    Guid Id, string Title, string Description, EventCategory Category, string Venue,
    DateTime StartUtc, DateTime EndUtc, int Capacity, EventStatus Status,
    string OrganiserId, string? OrganiserName,
    int ConfirmedCount, int WaitlistedCount, int SeatsLeft, DateTime CreatedUtc);

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public record ParticipantDto(Guid BookingId, string UserId, string FullName, string Email,
                             BookingStatus Status, DateTime BookedUtc, DateTime? CheckedInUtc);
