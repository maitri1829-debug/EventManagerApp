using System.Linq.Expressions;
using EventManagement.Infrastructure.Persistence;

namespace EventManagement.Infrastructure.Identity;

public class IdentityService(UserManager<ApplicationUser> users, AppDbContext db, TimeProvider clock) : IIdentityService
{
    public async Task<UserDto> CreateUserAsync(string fullName, string email, string password, string role, CancellationToken ct = default)
    {
        if (!Roles.All.Contains(role)) throw new ValidationException("role", "Unknown role.");

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = fullName,
            EmailConfirmed = true,
            IsActive = true,
            CreatedUtc = clock.GetUtcNow().UtcDateTime
        };

        ThrowIfFailed(await users.CreateAsync(user, password));
        ThrowIfFailed(await users.AddToRoleAsync(user, role));
        return new UserDto(user.Id, user.FullName, user.Email!, user.PhoneNumber, role, true);
    }

    public async Task<UserDto?> ValidateCredentialsAsync(string email, string password, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null) return null;

        if (await users.IsLockedOutAsync(user))
            throw new ForbiddenException("Too many failed sign-in attempts. Please try again in a few minutes.");

        if (!await users.CheckPasswordAsync(user, password))
        {
            await users.AccessFailedAsync(user);
            return null;
        }

        if (!user.IsActive) throw new ForbiddenException("This account has been disabled. Please contact an administrator.");

        await users.ResetAccessFailedCountAsync(user);
        return await FindByIdAsync(user.Id, ct);
    }

    public Task<UserDto?> FindByIdAsync(string id, CancellationToken ct = default)
        => Project(db.Users.Where(u => u.Id == id)).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyDictionary<string, UserDto>> GetUsersAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        var list = ids.Distinct().ToList();
        if (list.Count == 0) return new Dictionary<string, UserDto>();
        var found = await Project(db.Users.Where(u => list.Contains(u.Id))).ToListAsync(ct);
        return found.ToDictionary(u => u.Id);
    }

    public async Task<IReadOnlyList<UserDto>> ListUsersAsync(CancellationToken ct = default)
        => await Project(db.Users.OrderBy(u => u.FullName)).ToListAsync(ct);

    public Task<int> CountUsersAsync(CancellationToken ct = default) => db.Users.CountAsync(ct);

    public async Task<UserDto> UpdateProfileAsync(string id, string fullName, string? phoneNumber, CancellationToken ct = default)
    {
        var user = await RequireAsync(id);
        user.FullName = fullName;
        user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber;
        ThrowIfFailed(await users.UpdateAsync(user));
        return (await FindByIdAsync(id, ct))!;
    }

    public async Task SetRoleAsync(string id, string role, CancellationToken ct = default)
    {
        var user = await RequireAsync(id);
        var current = await users.GetRolesAsync(user);
        if (current.Count > 0) ThrowIfFailed(await users.RemoveFromRolesAsync(user, current));
        ThrowIfFailed(await users.AddToRoleAsync(user, role));
    }

    public async Task SetActiveAsync(string id, bool isActive, CancellationToken ct = default)
    {
        var user = await RequireAsync(id);
        user.IsActive = isActive;
        ThrowIfFailed(await users.UpdateAsync(user));
    }

    public async Task ChangePasswordAsync(string id, string currentPassword, string newPassword, CancellationToken ct = default)
    {
        var user = await RequireAsync(id);
        ThrowIfFailed(await users.ChangePasswordAsync(user, currentPassword, newPassword));
    }

    public async Task<string?> GeneratePasswordResetTokenAsync(string email, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(email);
        return user is null || !user.IsActive ? null : await users.GeneratePasswordResetTokenAsync(user);
    }

    public async Task ResetPasswordAsync(string email, string token, string newPassword, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(email) ?? throw new ValidationException("token", "Invalid or expired reset code.");
        var result = await users.ResetPasswordAsync(user, token, newPassword);
        if (!result.Succeeded && result.Errors.Any(e => e.Code == "InvalidToken"))
            throw new ValidationException("token", "Invalid or expired reset code.");
        ThrowIfFailed(result);
    }

    // ------------------------------------------------------------------ helpers

    private IQueryable<UserDto> Project(IQueryable<ApplicationUser> q) =>
        q.AsNoTracking().Select(u => new UserDto(
            u.Id, u.FullName, u.Email!, u.PhoneNumber,
            (from ur in db.UserRoles
             join r in db.Roles on ur.RoleId equals r.Id
             where ur.UserId == u.Id
             select r.Name).FirstOrDefault() ?? "",
            u.IsActive));

    private async Task<ApplicationUser> RequireAsync(string id)
        => await users.FindByIdAsync(id) ?? throw new NotFoundException("User not found.");

    private static void ThrowIfFailed(IdentityResult result)
    {
        if (result.Succeeded) return;
        var errors = result.Errors
            .GroupBy(e => e.Code)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
        throw new ValidationException(errors);
    }
}
