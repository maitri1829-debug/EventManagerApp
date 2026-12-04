using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs;

public class CreateBookingRequest
{
    [Required] public Guid EventId { get; set; }
}

public record BookingDto(
    Guid Id, Guid EventId, string EventTitle, DateTime EventStartUtc, string EventVenue,
    EventStatus EventStatus, BookingStatus Status, DateTime CreatedUtc,
    DateTime? CancelledUtc, DateTime? CheckedInUtc);
