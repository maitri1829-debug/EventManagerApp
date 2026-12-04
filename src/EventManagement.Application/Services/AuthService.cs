namespace EventManagement.Application.Services;

public class AuthService(IIdentityService identity, ITokenService tokens, UserNotifier notifier) : IAuthService
{
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        // Public sign-up always creates a Participant. Organisers/admins are created by a Super Admin.
        var user = await identity.CreateUserAsync(request.FullName.Trim(), request.Email.Trim(), request.Password, Roles.Participant, ct);
        return tokens.CreateToken(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await identity.ValidateCredentialsAsync(request.Email.Trim(), request.Password, ct)
                   ?? throw new UnauthorizedException("Invalid email or password.");
        return tokens.CreateToken(user);
    }

    public async Task<string?> ForgotPasswordAsync(string email, CancellationToken ct = default)
    {
        var token = await identity.GeneratePasswordResetTokenAsync(email.Trim(), ct);
        if (token is null) return null;

        await notifier.NotifyAddressAsync(email.Trim(), "Reset your password",
            $"Use this code on the 'Reset password' page to choose a new password:\n\n{token}\n\nIf you did not request this, ignore this e-mail.", ct);
        return token;
    }

    public Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
        => identity.ResetPasswordAsync(request.Email.Trim(), request.Token, request.NewPassword, ct);
}
