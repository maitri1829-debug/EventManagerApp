using EventManagement.Api.Extensions;

namespace EventManagement.Api.Controllers;

[ApiController]
[Route("api/events")]
[Authorize]
public class EventsController(IEventService events) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<EventDto>>> Search([FromQuery] EventSearchRequest query, CancellationToken ct)
        => Ok(await events.SearchAsync(query, User.ToActor(), ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<EventDto>> Get(Guid id, CancellationToken ct)
        => Ok(await events.GetAsync(id, User.ToActor(), ct));

    [HttpPost, Authorize(Roles = Roles.AdminOrOrganiser)]
    public async Task<ActionResult<EventDto>> Create(EventRequest request, CancellationToken ct)
    {
        var created = await events.CreateAsync(request, User.ToActor(), ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.AdminOrOrganiser)]
    public async Task<ActionResult<EventDto>> Update(Guid id, EventRequest request, CancellationToken ct)
        => Ok(await events.UpdateAsync(id, request, User.ToActor(), ct));

    [HttpPost("{id:guid}/publish"), Authorize(Roles = Roles.AdminOrOrganiser)]
    public async Task<ActionResult<EventDto>> Publish(Guid id, CancellationToken ct)
        => Ok(await events.PublishAsync(id, User.ToActor(), ct));

    [HttpPost("{id:guid}/cancel"), Authorize(Roles = Roles.AdminOrOrganiser)]
    public async Task<ActionResult<EventDto>> Cancel(Guid id, CancellationToken ct)
        => Ok(await events.CancelAsync(id, User.ToActor(), ct));

    [HttpDelete("{id:guid}"), Authorize(Roles = Roles.AdminOrOrganiser)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await events.DeleteAsync(id, User.ToActor(), ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/participants"), Authorize(Roles = Roles.AdminOrOrganiser)]
    public async Task<ActionResult<IReadOnlyList<ParticipantDto>>> Participants(Guid id, CancellationToken ct)
        => Ok(await events.GetParticipantsAsync(id, User.ToActor(), ct));
}
