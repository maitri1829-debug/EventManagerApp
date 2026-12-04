namespace EventManagement.Application.Services;

public class EventService(
    IEventRepository events,
    IBookingRepository bookings,
    IUnitOfWork uow,
    IIdentityService identity,
    UserNotifier notifier,
    TimeProvider clock) : IEventService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<PagedResult<EventDto>> SearchAsync(EventSearchRequest q, Actor actor, CancellationToken ct = default)
    {
        var status = q.Status;
        string? organiserId = null;
        var upcomingOnly = false;

        if (actor.IsAdmin)
        {
            // admins see everything
        }
        else if (actor.IsOrganiser && q.Mine)
        {
            organiserId = actor.UserId;   // own events in every status
        }
        else
        {
            status = EventStatus.Published; // everyone else browses published, upcoming events
            upcomingOnly = true;
        }

        var page = Math.Max(1, q.Page);
        var size = Math.Clamp(q.PageSize, 1, 100);
        var result = await events.SearchAsync(
            new EventFilter(q.Search, q.Category, status, organiserId, upcomingOnly, Now, page, size), ct);

        var organisers = await identity.GetUsersAsync(result.Items.Select(i => i.Event.OrganiserId).Distinct(), ct);
        return new PagedResult<EventDto>(result.Items.Select(i => Mappings.ToDto(i, organisers)).ToList(),
                                         result.Total, result.Page, result.PageSize);
    }

    public async Task<EventDto> GetAsync(Guid id, Actor actor, CancellationToken ct = default)
    {
        var s = await events.GetWithStatsAsync(id, ct) ?? throw new NotFoundException("Event not found.");
        var visible = actor.IsAdmin || s.Event.Status == EventStatus.Published || actor.Manages(s.Event);
        if (!visible) throw new NotFoundException("Event not found."); // do not reveal drafts

        return await ToDtoAsync(s, ct);
    }

    public async Task<EventDto> CreateAsync(EventRequest request, Actor actor, CancellationToken ct = default)
    {
        if (!actor.CanManageEvents) throw new ForbiddenException("Only organisers and admins can create events.");
        Validate(request, isCreate: true);

        var ev = new Event(request.Title, request.Description, request.Category, request.Venue,
            request.StartUtc.AsUtc(), request.EndUtc.AsUtc(), request.Capacity, actor.UserId, Now);

        await events.AddAsync(ev, ct);
        await uow.SaveChangesAsync(ct);
        return await ReloadAsync(ev.Id, ct);
    }

    public async Task<EventDto> UpdateAsync(Guid id, EventRequest request, Actor actor, CancellationToken ct = default)
    {
        var ev = await LoadManagedAsync(id, actor, ct);
        Validate(request, isCreate: false);

        var confirmed = await bookings.CountAsync(id, BookingStatus.Confirmed, ct);
        if (request.Capacity < confirmed)
            throw new ValidationException("capacity", $"Capacity cannot be lower than the {confirmed} confirmed booking(s).");

        ev.Update(request.Title, request.Description, request.Category, request.Venue,
            request.StartUtc.AsUtc(), request.EndUtc.AsUtc(), request.Capacity);

        // More seats than before -> let people from the waitlist in.
        var promoted = new List<Booking>();
        var free = ev.Capacity - confirmed;
        if (free > 0 && ev.Status == EventStatus.Published)
        {
            promoted.AddRange(await bookings.ListWaitlistedAsync(id, free, ct));
            foreach (var b in promoted) b.Promote();
        }

        await uow.SaveChangesAsync(ct);

        foreach (var b in promoted)
            await notifier.NotifyUserAsync(b.UserId, $"You're in: {ev.Title}",
                u => $"Hi {u.FullName}, a seat opened up and your waitlisted registration for \"{ev.Title}\" is now confirmed.", ct);

        return await ReloadAsync(id, ct);
    }

    public async Task<EventDto> PublishAsync(Guid id, Actor actor, CancellationToken ct = default)
    {
        var ev = await LoadManagedAsync(id, actor, ct);
        ev.Publish(Now);
        await uow.SaveChangesAsync(ct);
        return await ReloadAsync(id, ct);
    }

    public async Task<EventDto> CancelAsync(Guid id, Actor actor, CancellationToken ct = default)
    {
        var ev = await LoadManagedAsync(id, actor, ct);
        ev.Cancel();

        var active = await bookings.ListActiveForEventAsync(id, ct);
        foreach (var b in active) b.Cancel(Now);

        await uow.SaveChangesAsync(ct);

        foreach (var b in active)
            await notifier.NotifyUserAsync(b.UserId, $"Event cancelled: {ev.Title}",
                u => $"Hi {u.FullName}, we're sorry - \"{ev.Title}\" on {ev.StartUtc:f} UTC has been cancelled and your registration was released.", ct);

        return await ReloadAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, Actor actor, CancellationToken ct = default)
    {
        var ev = await LoadManagedAsync(id, actor, ct);
        if (await bookings.AnyForEventAsync(id, ct))
            throw new ConflictException("This event already has bookings and cannot be deleted. Cancel it instead.");

        events.Remove(ev);
        await uow.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ParticipantDto>> GetParticipantsAsync(Guid id, Actor actor, CancellationToken ct = default)
    {
        var ev = await LoadManagedAsync(id, actor, ct);
        var list = await bookings.ListForEventAsync(ev.Id, ct);
        var users = await identity.GetUsersAsync(list.Select(b => b.UserId).Distinct(), ct);

        return list.OrderBy(b => b.CreatedUtc)
            .Select(b =>
            {
                users.TryGetValue(b.UserId, out var u);
                return new ParticipantDto(b.Id, b.UserId, u?.FullName ?? "(deleted user)", u?.Email ?? "", b.Status, b.CreatedUtc, b.CheckedInUtc);
            }).ToList();
    }

    // ------------------------------------------------------------------ helpers

    private async Task<Event> LoadManagedAsync(Guid id, Actor actor, CancellationToken ct)
    {
        var ev = await events.GetByIdAsync(id, ct) ?? throw new NotFoundException("Event not found.");
        if (!actor.Manages(ev)) throw new ForbiddenException("You can only manage events that you organise.");
        return ev;
    }

    private async Task<EventDto> ReloadAsync(Guid id, CancellationToken ct)
    {
        var s = await events.GetWithStatsAsync(id, ct) ?? throw new NotFoundException("Event not found.");
        return await ToDtoAsync(s, ct);
    }

    private async Task<EventDto> ToDtoAsync(EventWithStats s, CancellationToken ct)
    {
        var organisers = await identity.GetUsersAsync(new[] { s.Event.OrganiserId }, ct);
        return Mappings.ToDto(s, organisers);
    }

    private void Validate(EventRequest r, bool isCreate)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(r.Title)) errors["title"] = new[] { "Title is required." };
        if (string.IsNullOrWhiteSpace(r.Venue)) errors["venue"] = new[] { "Venue is required." };
        if (r.Capacity is < 1 or > 100000) errors["capacity"] = new[] { "Capacity must be between 1 and 100000." };
        if (r.EndUtc.AsUtc() <= r.StartUtc.AsUtc()) errors["endUtc"] = new[] { "End time must be after the start time." };
        if (isCreate && r.StartUtc.AsUtc() <= Now) errors["startUtc"] = new[] { "Start time must be in the future." };

        if (errors.Count > 0) throw new ValidationException(errors);
    }
}
