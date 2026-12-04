namespace EventManagement.Tests;

public class EventServiceTests
{
    [Fact]
    public async Task Organiser_can_create_event_as_draft()
    {
        using var h = new Harness();
        var ev = await h.Events.CreateAsync(h.NewEventRequest(), h.Organiser);

        Assert.Equal(EventStatus.Draft, ev.Status);
        Assert.Equal("org1", ev.OrganiserId);
        Assert.Equal(2, ev.SeatsLeft);
    }

    [Fact]
    public async Task Participant_cannot_create_events()
    {
        using var h = new Harness();
        await Assert.ThrowsAsync<ForbiddenException>(() => h.Events.CreateAsync(h.NewEventRequest(), h.Participant("p1")));
    }

    [Fact]
    public async Task Create_rejects_end_before_start_and_past_start()
    {
        using var h = new Harness();
        var bad = h.NewEventRequest();
        bad.EndUtc = bad.StartUtc.AddHours(-1);
        await Assert.ThrowsAsync<ValidationException>(() => h.Events.CreateAsync(bad, h.Organiser));

        var past = h.NewEventRequest(daysAhead: -2);
        await Assert.ThrowsAsync<ValidationException>(() => h.Events.CreateAsync(past, h.Organiser));
    }

    [Fact]
    public async Task Organiser_cannot_edit_or_publish_someone_elses_event()
    {
        using var h = new Harness();
        var ev = await h.Events.CreateAsync(h.NewEventRequest(), h.Organiser);

        await Assert.ThrowsAsync<ForbiddenException>(() => h.Events.UpdateAsync(ev.Id, h.NewEventRequest(), h.OtherOrganiser));
        await Assert.ThrowsAsync<ForbiddenException>(() => h.Events.PublishAsync(ev.Id, h.OtherOrganiser));
        // ...but a Super Admin can
        var published = await h.Events.PublishAsync(ev.Id, h.Admin);
        Assert.Equal(EventStatus.Published, published.Status);
    }

    [Fact]
    public async Task Participants_only_see_published_events()
    {
        using var h = new Harness();
        var draft = await h.Events.CreateAsync(h.NewEventRequest(), h.Organiser);
        var published = await h.PublishedEventAsync();
        var participant = h.Participant("p1");

        var list = await h.Events.SearchAsync(new EventSearchRequest(), participant);
        Assert.Single(list.Items);
        Assert.Equal(published.Id, list.Items[0].Id);

        await Assert.ThrowsAsync<NotFoundException>(() => h.Events.GetAsync(draft.Id, participant));
    }

    [Fact]
    public async Task Organiser_sees_own_drafts_with_mine_filter()
    {
        using var h = new Harness();
        await h.Events.CreateAsync(h.NewEventRequest(), h.Organiser);
        await h.Events.CreateAsync(h.NewEventRequest(), h.OtherOrganiser);

        var mine = await h.Events.SearchAsync(new EventSearchRequest { Mine = true }, h.Organiser);
        Assert.Single(mine.Items);
    }

    [Fact]
    public async Task Capacity_cannot_drop_below_confirmed_bookings()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync(capacity: 3);
        await h.Bookings.BookAsync(ev.Id, h.Participant("p1"));
        await h.Bookings.BookAsync(ev.Id, h.Participant("p2"));

        var req = h.NewEventRequest(capacity: 1);
        await Assert.ThrowsAsync<ValidationException>(() => h.Events.UpdateAsync(ev.Id, req, h.Organiser));
    }

    [Fact]
    public async Task Increasing_capacity_promotes_waitlisted_people()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync(capacity: 1);
        var p1 = h.Participant("p1");
        var p2 = h.Participant("p2");
        await h.Bookings.BookAsync(ev.Id, p1);
        var waitlisted = await h.Bookings.BookAsync(ev.Id, p2);
        Assert.Equal(BookingStatus.Waitlisted, waitlisted.Status);

        await h.Events.UpdateAsync(ev.Id, h.NewEventRequest(capacity: 2), h.Organiser);

        var mine = await h.Bookings.GetMyBookingsAsync(p2);
        Assert.Equal(BookingStatus.Confirmed, mine.Single().Status);
    }

    [Fact]
    public async Task Cancelling_event_cancels_all_bookings_and_notifies()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync();
        var p1 = h.Participant("p1");
        await h.Bookings.BookAsync(ev.Id, p1);

        var cancelled = await h.Events.CancelAsync(ev.Id, h.Organiser);

        Assert.Equal(EventStatus.Cancelled, cancelled.Status);
        Assert.Equal(0, cancelled.ConfirmedCount);
        Assert.Equal(BookingStatus.Cancelled, (await h.Bookings.GetMyBookingsAsync(p1)).Single().Status);
        Assert.Contains(h.Notifications.Sent, m => m.Subject.StartsWith("Event cancelled"));
    }

    [Fact]
    public async Task Event_with_bookings_cannot_be_deleted()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync();
        await h.Bookings.BookAsync(ev.Id, h.Participant("p1"));
        await Assert.ThrowsAsync<ConflictException>(() => h.Events.DeleteAsync(ev.Id, h.Organiser));

        var draft = await h.Events.CreateAsync(h.NewEventRequest(), h.Organiser);
        await h.Events.DeleteAsync(draft.Id, h.Organiser);
        await Assert.ThrowsAsync<NotFoundException>(() => h.Events.GetAsync(draft.Id, h.Admin));
    }
}
