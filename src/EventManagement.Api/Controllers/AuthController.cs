using EventManagement.Api.Extensions;

namespace EventManagement.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService auth, IUserService users, IConfiguration config) : ControllerBase
{
    [AllowAnonymous, HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct)
        => Ok(await auth.RegisterAsync(request, ct));

    [AllowAnonymous, HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
        => Ok(await auth.LoginAsync(request, ct));

    /// <summary>
    /// Always answers 200 so the endpoint cannot be used to discover registered e-mails.
    /// The reset code is returned in the body ONLY when Auth:ExposeResetToken is true (local demos).
    /// </summary>
    [AllowAnonymous, HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        var token = await auth.ForgotPasswordAsync(request.Email, ct);
        var expose = config.GetValue<bool>("Auth:ExposeResetToken");
        return Ok(new
        {
            message = "If that e-mail is registered, a reset code has been sent.",
            resetToken = expose ? token : null
        });
    }

    [AllowAnonymous, HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        await auth.ResetPasswordAsync(request, ct);
        return NoContent();
    }

    [Authorize, HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct) => Ok(await users.GetProfileAsync(User.ToActor(), ct));

    [Authorize, HttpPut("me")]
    public async Task<ActionResult<UserDto>> UpdateMe(UpdateProfileRequest request, CancellationToken ct)
        => Ok(await users.UpdateProfileAsync(User.ToActor(), request, ct));

    [Authorize, HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await users.ChangePasswordAsync(User.ToActor(), request, ct);
        return NoContent();
    }
}
