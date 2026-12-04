using EventManagement.Api.Extensions;

namespace EventManagement.Api.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public class BookingsController(IBookingService bookings) : ControllerBase
{
    /// <summary>Register for an event (confirmed, or waitlisted when the event is full).</summary>
    [HttpPost]
    public async Task<ActionResult<BookingDto>> Book(CreateBookingRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await bookings.BookAsync(request.EventId, User.ToActor(), ct));

    /// <summary>Booking history of the signed-in user.</summary>
    [HttpGet("my")]
    public async Task<ActionResult<IReadOnlyList<BookingDto>>> My(CancellationToken ct)
        => Ok(await bookings.GetMyBookingsAsync(User.ToActor(), ct));

    /// <summary>Cancel a booking (owner, the event's organiser, or an admin).</summary>
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BookingDto>> Cancel(Guid id, CancellationToken ct)
        => Ok(await bookings.CancelAsync(id, User.ToActor(), ct));

    [HttpPost("{id:guid}/check-in"), Authorize(Roles = Roles.AdminOrOrganiser)]
    public async Task<ActionResult<BookingDto>> CheckIn(Guid id, CancellationToken ct)
        => Ok(await bookings.CheckInAsync(id, User.ToActor(), ct));
}
