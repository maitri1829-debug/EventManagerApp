using Microsoft.Extensions.Logging;

namespace EventManagement.Application.Services;

/// <summary>Sends e-mails to users without ever failing the business operation that triggered them.</summary>
public class UserNotifier(IIdentityService identity, INotificationService notifications, ILogger<UserNotifier> logger)
{
    public async Task NotifyUserAsync(string userId, string subject, Func<UserDto, string> body, CancellationToken ct = default)
    {
        try
        {
            var user = await identity.FindByIdAsync(userId, ct);
            if (user is null) return;
            await notifications.SendAsync(user.Email, subject, body(user), ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not send notification '{Subject}' to user {UserId}", subject, userId);
        }
    }

    public async Task NotifyAddressAsync(string email, string subject, string body, CancellationToken ct = default)
    {
        try { await notifications.SendAsync(email, subject, body, ct); }
        catch (Exception ex) { logger.LogWarning(ex, "Could not send notification '{Subject}'", subject); }
    }
}
