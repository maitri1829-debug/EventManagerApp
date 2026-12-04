namespace EventManagement.Tests;

public class DomainTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    private static Event NewEvent(int capacity = 10, int daysAhead = 3) =>
        new("Title", "d", EventCategory.Conference, "Hall", Now.AddDays(daysAhead), Now.AddDays(daysAhead).AddHours(2), capacity, "org", Now);

    [Fact]
    public void New_event_starts_as_draft()
        => Assert.Equal(EventStatus.Draft, NewEvent().Status);

    [Fact]
    public void Event_requires_end_after_start()
        => Assert.Throws<DomainException>(() =>
            new Event("T", "", EventCategory.Webinar, "V", Now.AddDays(1), Now.AddDays(1), 5, "org", Now));

    [Fact]
    public void Event_requires_positive_capacity()
        => Assert.Throws<DomainException>(() => NewEvent(capacity: 0));

    [Fact]
    public void Draft_can_be_published_but_not_twice()
    {
        var ev = NewEvent();
        ev.Publish(Now);
        Assert.Equal(EventStatus.Published, ev.Status);
        Assert.Throws<DomainException>(() => ev.Publish(Now));
    }

    [Fact]
    public void Cannot_publish_event_that_already_started()
        => Assert.Throws<DomainException>(() => NewEvent(daysAhead: -1).Publish(Now));

    [Fact]
    public void Cancelled_event_is_not_open_and_cannot_be_edited()
    {
        var ev = NewEvent();
        ev.Publish(Now);
        ev.Cancel();
        Assert.False(ev.IsOpenForBooking(Now));
        Assert.Throws<DomainException>(() => ev.Update("T", "", EventCategory.Webinar, "V", Now.AddDays(2), Now.AddDays(2).AddHours(1), 5));
    }

    [Fact]
    public void Booking_state_transitions()
    {
        var b = new Booking(Guid.NewGuid(), "u1", BookingStatus.Waitlisted, Now);
        Assert.Throws<DomainException>(() => b.CheckIn(Now)); // waitlisted people cannot check in
        b.Promote();
        Assert.Equal(BookingStatus.Confirmed, b.Status);
        b.CheckIn(Now);
        Assert.NotNull(b.CheckedInUtc);
        b.Cancel(Now);
        Assert.False(b.IsActive);
        Assert.Throws<DomainException>(() => b.Cancel(Now));
    }
}
