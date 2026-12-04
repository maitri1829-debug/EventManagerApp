using EventManagement.Domain.Enums;
using EventManagement.Domain.Exceptions;

namespace EventManagement.Domain.Entities;

/// <summary>A participant's registration for an event (confirmed, waitlisted or cancelled).</summary>
public class Booking
{
    private Booking() { } // EF Core

    public Booking(Guid eventId, string userId, BookingStatus status, DateTime createdUtc)
    {
        if (string.IsNullOrWhiteSpace(userId)) throw new DomainException("A booking must belong to a user.");
        if (status == BookingStatus.Cancelled) throw new DomainException("A new booking cannot start as cancelled.");

        EventId = eventId;
        UserId = userId;
        Status = status;
        CreatedUtc = createdUtc;
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid EventId { get; private set; }
    public string UserId { get; private set; } = "";
    public BookingStatus Status { get; private set; }
    public DateTime CreatedUtc { get; private set; }
    public DateTime? CancelledUtc { get; private set; }
    public DateTime? CheckedInUtc { get; private set; }
    public DateTime? ReminderSentUtc { get; private set; }

    public Event Event { get; private set; } = null!;

    public bool IsActive => Status != BookingStatus.Cancelled;

    public void Cancel(DateTime nowUtc)
    {
        if (Status == BookingStatus.Cancelled) throw new DomainException("The booking is already cancelled.");
        Status = BookingStatus.Cancelled;
        CancelledUtc = nowUtc;
    }

    public void Promote()
    {
        if (Status != BookingStatus.Waitlisted) throw new DomainException("Only waitlisted bookings can be promoted.");
        Status = BookingStatus.Confirmed;
    }

    public void CheckIn(DateTime nowUtc)
    {
        if (Status != BookingStatus.Confirmed) throw new DomainException("Only confirmed bookings can be checked in.");
        CheckedInUtc ??= nowUtc;
    }

    public void MarkReminderSent(DateTime nowUtc) => ReminderSentUtc = nowUtc;
}
