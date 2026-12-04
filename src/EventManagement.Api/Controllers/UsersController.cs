using EventManagement.Api.Extensions;

namespace EventManagement.Api.Controllers;

/// <summary>User & role administration - Super Admin only.</summary>
[ApiController]
[Route("api/users")]
[Authorize(Roles = Roles.SuperAdmin)]
public class UsersController(IUserService users) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> List(CancellationToken ct)
        => Ok(await users.ListAsync(User.ToActor(), ct));

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request, CancellationToken ct)
        => Ok(await users.CreateAsync(User.ToActor(), request, ct));

    [HttpPut("{id}/role")]
    public async Task<IActionResult> SetRole(string id, SetRoleRequest request, CancellationToken ct)
    {
        await users.SetRoleAsync(User.ToActor(), id, request.Role, ct);
        return NoContent();
    }

    [HttpPut("{id}/status")]
    public async Task<IActionResult> SetStatus(string id, SetStatusRequest request, CancellationToken ct)
    {
        await users.SetActiveAsync(User.ToActor(), id, request.IsActive, ct);
        return NoContent();
    }
}
