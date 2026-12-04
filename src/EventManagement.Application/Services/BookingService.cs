namespace EventManagement.Application.Services;

public class BookingService(
    IEventRepository events,
    IBookingRepository bookings,
    IUnitOfWork uow,
    UserNotifier notifier,
    TimeProvider clock) : IBookingService
{
    private const int MaxAttempts = 3;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<BookingDto> BookAsync(Guid eventId, Actor actor, CancellationToken ct = default)
        => WithRetryAsync(() => TryBookAsync(eventId, actor, ct));

    public Task<BookingDto> CancelAsync(Guid bookingId, Actor actor, CancellationToken ct = default)
        => WithRetryAsync(() => TryCancelAsync(bookingId, actor, ct));

    public async Task<BookingDto> CheckInAsync(Guid bookingId, Actor actor, CancellationToken ct = default)
    {
        var booking = await bookings.GetByIdAsync(bookingId, ct) ?? throw new NotFoundException("Booking not found.");
        if (!actor.Manages(booking.Event)) throw new ForbiddenException("Only the organiser or an admin can check participants in.");
        if (booking.Event.Status is not (EventStatus.Published or EventStatus.Completed))
            throw new ConflictException("Check-in is only possible for published or completed events.");

        booking.CheckIn(Now);
        await uow.SaveChangesAsync(ct);
        return Mappings.ToDto(booking, booking.Event);
    }

    public async Task<IReadOnlyList<BookingDto>> GetMyBookingsAsync(Actor actor, CancellationToken ct = default)
    {
        var list = await bookings.ListForUserAsync(actor.UserId, ct);
        return list.OrderByDescending(b => b.Event.StartUtc).Select(b => Mappings.ToDto(b, b.Event)).ToList();
    }

    // ------------------------------------------------------------------ booking

    private async Task<BookingDto> TryBookAsync(Guid eventId, Actor actor, CancellationToken ct)
    {
        var ev = await events.GetByIdAsync(eventId, ct) ?? throw new NotFoundException("Event not found.");

        if (!ev.IsOpenForBooking(Now))
            throw new ConflictException("This event is not open for booking.");

        if (await bookings.GetActiveAsync(eventId, actor.UserId, ct) is not null)
            throw new ConflictException("You are already registered for this event.");

        // Capacity control: confirmed if a seat is free, otherwise the participant joins the waitlist.
        var confirmed = await bookings.CountAsync(eventId, BookingStatus.Confirmed, ct);
        var status = confirmed < ev.Capacity ? BookingStatus.Confirmed : BookingStatus.Waitlisted;

        var booking = new Booking(eventId, actor.UserId, status, Now);
        ev.Touch(); // bumps the version -> concurrent bookings of the last seat conflict instead of overbooking
        await bookings.AddAsync(booking, ct);
        await uow.SaveChangesAsync(ct);

        if (status == BookingStatus.Confirmed)
            await notifier.NotifyUserAsync(actor.UserId, $"Booking confirmed: {ev.Title}",
                u => $"Hi {u.FullName}, your seat for \"{ev.Title}\" at {ev.Venue} on {ev.StartUtc:f} UTC is confirmed.", ct);
        else
            await notifier.NotifyUserAsync(actor.UserId, $"You're on the waitlist: {ev.Title}",
                u => $"Hi {u.FullName}, \"{ev.Title}\" is full. You are on the waitlist and will be confirmed automatically if a seat opens up.", ct);

        return Mappings.ToDto(booking, ev);
    }

    // ------------------------------------------------------------------ cancelling

    private async Task<BookingDto> TryCancelAsync(Guid bookingId, Actor actor, CancellationToken ct)
    {
        var booking = await bookings.GetByIdAsync(bookingId, ct) ?? throw new NotFoundException("Booking not found.");
        var ev = booking.Event;

        var isOwner = booking.UserId == actor.UserId;
        var isManager = actor.Manages(ev);
        if (!isOwner && !isManager) throw new ForbiddenException("You can only cancel your own bookings.");

        if (booking.Status == BookingStatus.Cancelled) throw new ConflictException("The booking is already cancelled.");
        if (isOwner && !isManager && ev.StartUtc <= Now)
            throw new ConflictException("Bookings cannot be cancelled after the event has started.");

        var wasConfirmed = booking.Status == BookingStatus.Confirmed;
        booking.Cancel(Now);
        ev.Touch();

        // A freed seat goes to the longest-waiting person.
        Booking? promoted = null;
        if (wasConfirmed && ev.IsOpenForBooking(Now))
        {
            promoted = (await bookings.ListWaitlistedAsync(ev.Id, 1, ct)).FirstOrDefault();
            promoted?.Promote();
        }

        await uow.SaveChangesAsync(ct);

        await notifier.NotifyUserAsync(booking.UserId, $"Booking cancelled: {ev.Title}",
            u => $"Hi {u.FullName}, your registration for \"{ev.Title}\" has been cancelled.", ct);

        if (promoted is not null)
            await notifier.NotifyUserAsync(promoted.UserId, $"You're in: {ev.Title}",
                u => $"Hi {u.FullName}, a seat opened up and your waitlisted registration for \"{ev.Title}\" is now confirmed.", ct);

        return Mappings.ToDto(booking, ev);
    }

    // ------------------------------------------------------------------ retry on conflicts

    private async Task<T> WithRetryAsync<T>(Func<Task<T>> action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await action();
            }
            catch (ConcurrencyConflictException) when (attempt < MaxAttempts)
            {
                uow.Reset(); // drop stale tracked entities and try again with fresh data
            }
        }
    }
}
