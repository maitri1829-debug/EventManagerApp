namespace EventManagement.Tests;

public class BookingServiceTests
{
    [Fact]
    public async Task Booking_with_free_seat_is_confirmed_and_participant_notified()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync(capacity: 2);

        var booking = await h.Bookings.BookAsync(ev.Id, h.Participant("p1"));

        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.Equal(1, (await h.Events.GetAsync(ev.Id, h.Admin)).SeatsLeft);
        Assert.Contains(h.Notifications.Sent, m => m.To == "p1@test.local" && m.Subject.StartsWith("Booking confirmed"));
    }

    [Fact]
    public async Task Full_event_puts_participant_on_waitlist_instead_of_overbooking()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync(capacity: 1);

        var first = await h.Bookings.BookAsync(ev.Id, h.Participant("p1"));
        var second = await h.Bookings.BookAsync(ev.Id, h.Participant("p2"));

        Assert.Equal(BookingStatus.Confirmed, first.Status);
        Assert.Equal(BookingStatus.Waitlisted, second.Status);
        var dto = await h.Events.GetAsync(ev.Id, h.Admin);
        Assert.Equal(1, dto.ConfirmedCount);
        Assert.Equal(1, dto.WaitlistedCount);
        Assert.Equal(0, dto.SeatsLeft);
    }

    [Fact]
    public async Task Duplicate_registration_is_rejected()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync();
        var p = h.Participant("p1");
        await h.Bookings.BookAsync(ev.Id, p);

        await Assert.ThrowsAsync<ConflictException>(() => h.Bookings.BookAsync(ev.Id, p));
    }

    [Fact]
    public async Task Draft_cancelled_and_started_events_cannot_be_booked()
    {
        using var h = new Harness();
        var p = h.Participant("p1");

        var draft = await h.Events.CreateAsync(h.NewEventRequest(), h.Organiser);
        await Assert.ThrowsAsync<ConflictException>(() => h.Bookings.BookAsync(draft.Id, p));

        var cancelled = await h.PublishedEventAsync();
        await h.Events.CancelAsync(cancelled.Id, h.Organiser);
        await Assert.ThrowsAsync<ConflictException>(() => h.Bookings.BookAsync(cancelled.Id, p));

        var started = await h.PublishedEventAsync(daysAhead: 1);
        h.Clock.Now = h.Clock.Now.AddDays(2);
        await Assert.ThrowsAsync<ConflictException>(() => h.Bookings.BookAsync(started.Id, p));
    }

    [Fact]
    public async Task Cancelling_a_confirmed_booking_promotes_the_oldest_waitlisted_person()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync(capacity: 1);
        var p1 = h.Participant("p1");
        var p2 = h.Participant("p2");
        var p3 = h.Participant("p3");

        var confirmed = await h.Bookings.BookAsync(ev.Id, p1);
        h.Clock.Now = h.Clock.Now.AddMinutes(1);
        await h.Bookings.BookAsync(ev.Id, p2);
        h.Clock.Now = h.Clock.Now.AddMinutes(1);
        await h.Bookings.BookAsync(ev.Id, p3);

        await h.Bookings.CancelAsync(confirmed.Id, p1);

        Assert.Equal(BookingStatus.Confirmed, (await h.Bookings.GetMyBookingsAsync(p2)).Single().Status);
        Assert.Equal(BookingStatus.Waitlisted, (await h.Bookings.GetMyBookingsAsync(p3)).Single().Status);
        Assert.Contains(h.Notifications.Sent, m => m.To == "p2@test.local" && m.Subject.StartsWith("You're in"));
    }

    [Fact]
    public async Task Cancelling_a_waitlisted_booking_does_not_promote_anyone()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync(capacity: 1);
        var p1 = h.Participant("p1");
        var p2 = h.Participant("p2");
        await h.Bookings.BookAsync(ev.Id, p1);
        var waitlisted = await h.Bookings.BookAsync(ev.Id, p2);

        await h.Bookings.CancelAsync(waitlisted.Id, p2);

        var dto = await h.Events.GetAsync(ev.Id, h.Admin);
        Assert.Equal(1, dto.ConfirmedCount);
        Assert.Equal(0, dto.WaitlistedCount);
    }

    [Fact]
    public async Task Participant_can_rebook_after_cancelling_and_history_keeps_both()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync();
        var p = h.Participant("p1");

        var first = await h.Bookings.BookAsync(ev.Id, p);
        await h.Bookings.CancelAsync(first.Id, p);
        await h.Bookings.BookAsync(ev.Id, p);

        var history = await h.Bookings.GetMyBookingsAsync(p);
        Assert.Equal(2, history.Count);
        Assert.Single(history, b => b.Status == BookingStatus.Confirmed);
        Assert.Single(history, b => b.Status == BookingStatus.Cancelled);
    }

    [Fact]
    public async Task Participant_cannot_cancel_someone_elses_booking_but_organiser_can()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync();
        var p1 = h.Participant("p1");
        var p2 = h.Participant("p2");
        var booking = await h.Bookings.BookAsync(ev.Id, p1);

        await Assert.ThrowsAsync<ForbiddenException>(() => h.Bookings.CancelAsync(booking.Id, p2));
        await Assert.ThrowsAsync<ForbiddenException>(() => h.Bookings.CancelAsync(booking.Id, h.OtherOrganiser));

        var cancelled = await h.Bookings.CancelAsync(booking.Id, h.Organiser);
        Assert.Equal(BookingStatus.Cancelled, cancelled.Status);
    }

    [Fact]
    public async Task Participant_cannot_cancel_after_event_started()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync(daysAhead: 1);
        var p = h.Participant("p1");
        var booking = await h.Bookings.BookAsync(ev.Id, p);

        h.Clock.Now = h.Clock.Now.AddDays(2);

        await Assert.ThrowsAsync<ConflictException>(() => h.Bookings.CancelAsync(booking.Id, p));
    }

    [Fact]
    public async Task Check_in_is_restricted_to_managers_and_confirmed_bookings()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync(capacity: 1);
        var p1 = h.Participant("p1");
        var p2 = h.Participant("p2");
        var confirmed = await h.Bookings.BookAsync(ev.Id, p1);
        var waitlisted = await h.Bookings.BookAsync(ev.Id, p2);

        await Assert.ThrowsAsync<ForbiddenException>(() => h.Bookings.CheckInAsync(confirmed.Id, p1));
        await Assert.ThrowsAsync<DomainException>(() => h.Bookings.CheckInAsync(waitlisted.Id, h.Organiser));

        var done = await h.Bookings.CheckInAsync(confirmed.Id, h.Organiser);
        Assert.NotNull(done.CheckedInUtc);
    }

    [Fact]
    public async Task Background_job_sends_one_reminder_within_24_hours_and_completes_finished_events()
    {
        using var h = new Harness();
        var soon = await h.PublishedEventAsync(daysAhead: 1);
        var p = h.Participant("p1");
        await h.Bookings.BookAsync(soon.Id, p);

        h.Clock.Now = h.Clock.Now.AddHours(1); // event now starts in ~23h
        await h.Jobs.RunAsync();
        await h.Jobs.RunAsync(); // second run must not send again

        Assert.Single(h.Notifications.Sent, m => m.Subject.StartsWith("Reminder"));

        h.Clock.Now = h.Clock.Now.AddDays(3); // well after the event ended
        await h.Jobs.RunAsync();
        Assert.Equal(EventStatus.Completed, (await h.Events.GetAsync(soon.Id, h.Admin)).Status);
    }
}
