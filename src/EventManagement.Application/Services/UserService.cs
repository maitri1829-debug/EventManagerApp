namespace EventManagement.Application.Services;

public class UserService(IIdentityService identity) : IUserService
{
    public async Task<UserDto> GetProfileAsync(Actor actor, CancellationToken ct = default)
        => await identity.FindByIdAsync(actor.UserId, ct) ?? throw new NotFoundException("User not found.");

    public Task<UserDto> UpdateProfileAsync(Actor actor, UpdateProfileRequest request, CancellationToken ct = default)
        => identity.UpdateProfileAsync(actor.UserId, request.FullName.Trim(), request.PhoneNumber?.Trim(), ct);

    public Task ChangePasswordAsync(Actor actor, ChangePasswordRequest request, CancellationToken ct = default)
        => identity.ChangePasswordAsync(actor.UserId, request.CurrentPassword, request.NewPassword, ct);

    public Task<IReadOnlyList<UserDto>> ListAsync(Actor actor, CancellationToken ct = default)
    {
        RequireAdmin(actor);
        return identity.ListUsersAsync(ct);
    }

    public Task<UserDto> CreateAsync(Actor actor, CreateUserRequest request, CancellationToken ct = default)
    {
        RequireAdmin(actor);
        EnsureValidRole(request.Role);
        return identity.CreateUserAsync(request.FullName.Trim(), request.Email.Trim(), request.Password, request.Role, ct);
    }

    public Task SetRoleAsync(Actor actor, string userId, string role, CancellationToken ct = default)
    {
        RequireAdmin(actor);
        EnsureValidRole(role);
        if (userId == actor.UserId) throw new ConflictException("You cannot change your own role.");
        return identity.SetRoleAsync(userId, role, ct);
    }

    public Task SetActiveAsync(Actor actor, string userId, bool isActive, CancellationToken ct = default)
    {
        RequireAdmin(actor);
        if (userId == actor.UserId) throw new ConflictException("You cannot disable your own account.");
        return identity.SetActiveAsync(userId, isActive, ct);
    }

    private static void RequireAdmin(Actor actor)
    {
        if (!actor.IsAdmin) throw new ForbiddenException("Only a Super Admin can manage users.");
    }

    private static void EnsureValidRole(string role)
    {
        if (!Roles.All.Contains(role))
            throw new ValidationException("role", $"Role must be one of: {string.Join(", ", Roles.All)}.");
    }
}
