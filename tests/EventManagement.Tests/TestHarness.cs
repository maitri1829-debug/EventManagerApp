using EventManagement.Infrastructure.Persistence;
using EventManagement.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace EventManagement.Tests;

public class FakeClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
}

public class FakeIdentityService : IIdentityService
{
    public Dictionary<string, UserDto> Users { get; } = new();

    public UserDto Add(string id, string role, string? name = null) =>
        Users[id] = new UserDto(id, name ?? id, $"{id}@test.local", null, role, true);

    public Task<UserDto?> FindByIdAsync(string id, CancellationToken ct = default) =>
        Task.FromResult(Users.GetValueOrDefault(id));

    public Task<IReadOnlyDictionary<string, UserDto>> GetUsersAsync(IEnumerable<string> ids, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<string, UserDto>>(Users.Where(u => ids.Contains(u.Key)).ToDictionary(u => u.Key, u => u.Value));

    public Task<IReadOnlyList<UserDto>> ListUsersAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<UserDto>>(Users.Values.ToList());

    public Task<int> CountUsersAsync(CancellationToken ct = default) => Task.FromResult(Users.Count);

    public Task<UserDto> CreateUserAsync(string fullName, string email, string password, string role, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<UserDto?> ValidateCredentialsAsync(string email, string password, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<UserDto> UpdateProfileAsync(string id, string fullName, string? phoneNumber, CancellationToken ct = default) => throw new NotSupportedException();
    public Task SetRoleAsync(string id, string role, CancellationToken ct = default) => throw new NotSupportedException();
    public Task SetActiveAsync(string id, bool isActive, CancellationToken ct = default) => throw new NotSupportedException();
    public Task ChangePasswordAsync(string id, string currentPassword, string newPassword, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<string?> GeneratePasswordResetTokenAsync(string email, CancellationToken ct = default) => throw new NotSupportedException();
    public Task ResetPasswordAsync(string email, string token, string newPassword, CancellationToken ct = default) => throw new NotSupportedException();
}

public class FakeNotifications : INotificationService
{
    public List<(string To, string Subject, string Body)> Sent { get; } = new();

    public Task SendAsync(string toEmail, string subject, string body, CancellationToken ct = default)
    {
        Sent.Add((toEmail, subject, body));
        return Task.CompletedTask;
    }
}

/// <summary>Wires the real application services + repositories to an isolated in-memory database.</summary>
public sealed class Harness : IDisposable
{
    public FakeClock Clock { get; } = new();
    public FakeIdentityService Identity { get; } = new();
    public FakeNotifications Notifications { get; } = new();
    public AppDbContext Db { get; }
    public IEventService Events { get; }
    public IBookingService Bookings { get; }
    public IReportService Reports { get; }
    public IBackgroundJobService Jobs { get; }

    public Actor Admin { get; }
    public Actor Organiser { get; }
    public Actor OtherOrganiser { get; }

    public Harness()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase("tests-" + Guid.NewGuid())
            .Options;
        Db = new AppDbContext(options);

        var eventRepo = new EventRepository(Db);
        var bookingRepo = new BookingRepository(Db);
        var uow = new UnitOfWork(Db);
        var notifier = new UserNotifier(Identity, Notifications, NullLogger<UserNotifier>.Instance);

        Events = new EventService(eventRepo, bookingRepo, uow, Identity, notifier, Clock);
        Bookings = new BookingService(eventRepo, bookingRepo, uow, notifier, Clock);
        Reports = new ReportService(eventRepo, bookingRepo, Identity, Clock);
        Jobs = new BackgroundJobService(eventRepo, bookingRepo, uow, notifier, Clock);

        Identity.Add("admin", Roles.SuperAdmin);
        Identity.Add("org1", Roles.Organiser);
        Identity.Add("org2", Roles.Organiser);
        Admin = new Actor("admin", Roles.SuperAdmin);
        Organiser = new Actor("org1", Roles.Organiser);
        OtherOrganiser = new Actor("org2", Roles.Organiser);
    }

    public Actor Participant(string id)
    {
        Identity.Add(id, Roles.Participant);
        return new Actor(id, Roles.Participant);
    }

    public EventRequest NewEventRequest(int capacity = 2, int daysAhead = 5) => new()
    {
        Title = "Workshop", Description = "desc", Category = EventCategory.Workshop, Venue = "Room 1",
        StartUtc = Clock.Now.UtcDateTime.AddDays(daysAhead), EndUtc = Clock.Now.UtcDateTime.AddDays(daysAhead).AddHours(2),
        Capacity = capacity
    };

    /// <summary>Creates and publishes an event owned by <see cref="Organiser"/>.</summary>
    public async Task<EventDto> PublishedEventAsync(int capacity = 2, int daysAhead = 5)
    {
        var created = await Events.CreateAsync(NewEventRequest(capacity, daysAhead), Organiser);
        return await Events.PublishAsync(created.Id, Organiser);
    }

    public void Dispose() => Db.Dispose();
}
