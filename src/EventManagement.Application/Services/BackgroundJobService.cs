namespace EventManagement.Application.Services;

public class BackgroundJobService(
    IEventRepository events,
    IBookingRepository bookings,
    IUnitOfWork uow,
    UserNotifier notifier,
    TimeProvider clock) : IBackgroundJobService
{
    public async Task RunAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await SendRemindersAsync(now, ct);
        await CompleteFinishedEventsAsync(now, ct);
    }

    private async Task SendRemindersAsync(DateTime now, CancellationToken ct)
    {
        var due = await bookings.ListDueForReminderAsync(now, now.AddHours(24), ct);
        if (due.Count == 0) return;

        foreach (var b in due) b.MarkReminderSent(now);
        await uow.SaveChangesAsync(ct); // mark first, so a crash never causes duplicate reminders

        foreach (var b in due)
            await notifier.NotifyUserAsync(b.UserId, $"Reminder: {b.Event.Title} is coming up",
                u => $"Hi {u.FullName}, \"{b.Event.Title}\" starts on {b.Event.StartUtc:f} UTC at {b.Event.Venue}. See you there!", ct);
    }

    private async Task CompleteFinishedEventsAsync(DateTime now, CancellationToken ct)
    {
        var ended = await events.ListEndedPublishedAsync(now, ct);
        if (ended.Count == 0) return;

        foreach (var ev in ended) ev.Complete(now);
        await uow.SaveChangesAsync(ct);
    }
}
