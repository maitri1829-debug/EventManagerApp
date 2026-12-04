using System.Security.Claims;

namespace EventManagement.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static Actor ToActor(this ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier)
                 ?? throw new UnauthorizedException("Invalid token.");
        var role = user.FindFirstValue(ClaimTypes.Role) ?? Roles.Participant;
        return new Actor(id, role);
    }
}
