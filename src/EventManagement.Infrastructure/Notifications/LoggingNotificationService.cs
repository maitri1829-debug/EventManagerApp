using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Notifications;

/// <summary>
/// Placeholder e-mail sender: writes the message to the log. Swap this class for an SMTP / SendGrid /
/// Azure Communication Services implementation of <see cref="INotificationService"/> without touching any other code.
/// </summary>
public class LoggingNotificationService(ILogger<LoggingNotificationService> logger) : INotificationService
{
    public Task SendAsync(string toEmail, string subject, string body, CancellationToken ct = default)
    {
        logger.LogInformation("EMAIL to {To} | {Subject} | {Body}", toEmail, subject, body);
        return Task.CompletedTask;
    }
}
