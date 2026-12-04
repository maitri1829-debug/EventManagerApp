namespace EventManagement.Application.Abstractions;

public interface IIdentityService
{
    Task<UserDto> CreateUserAsync(string fullName, string email, string password, string role, CancellationToken ct = default);
    /// <summary>Returns null for unknown user / wrong password. Throws Forbidden for locked or disabled accounts.</summary>
    Task<UserDto?> ValidateCredentialsAsync(string email, string password, CancellationToken ct = default);
    Task<UserDto?> FindByIdAsync(string id, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, UserDto>> GetUsersAsync(IEnumerable<string> ids, CancellationToken ct = default);
    Task<IReadOnlyList<UserDto>> ListUsersAsync(CancellationToken ct = default);
    Task<int> CountUsersAsync(CancellationToken ct = default);
    Task<UserDto> UpdateProfileAsync(string id, string fullName, string? phoneNumber, CancellationToken ct = default);
    Task SetRoleAsync(string id, string role, CancellationToken ct = default);
    Task SetActiveAsync(string id, bool isActive, CancellationToken ct = default);
    Task ChangePasswordAsync(string id, string currentPassword, string newPassword, CancellationToken ct = default);
    Task<string?> GeneratePasswordResetTokenAsync(string email, CancellationToken ct = default);
    Task ResetPasswordAsync(string email, string token, string newPassword, CancellationToken ct = default);
}

public interface ITokenService
{
    AuthResponse CreateToken(UserDto user);
}

public interface INotificationService
{
    Task SendAsync(string toEmail, string subject, string body, CancellationToken ct = default);
}

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    /// <summary>Returns the reset token (or null when the e-mail is unknown). The API decides whether to expose it.</summary>
    Task<string?> ForgotPasswordAsync(string email, CancellationToken ct = default);
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);
}

public interface IUserService
{
    Task<UserDto> GetProfileAsync(Actor actor, CancellationToken ct = default);
    Task<UserDto> UpdateProfileAsync(Actor actor, UpdateProfileRequest request, CancellationToken ct = default);
    Task ChangePasswordAsync(Actor actor, ChangePasswordRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<UserDto>> ListAsync(Actor actor, CancellationToken ct = default);
    Task<UserDto> CreateAsync(Actor actor, CreateUserRequest request, CancellationToken ct = default);
    Task SetRoleAsync(Actor actor, string userId, string role, CancellationToken ct = default);
    Task SetActiveAsync(Actor actor, string userId, bool isActive, CancellationToken ct = default);
}

public interface IEventService
{
    Task<PagedResult<EventDto>> SearchAsync(EventSearchRequest query, Actor actor, CancellationToken ct = default);
    Task<EventDto> GetAsync(Guid id, Actor actor, CancellationToken ct = default);
    Task<EventDto> CreateAsync(EventRequest request, Actor actor, CancellationToken ct = default);
    Task<EventDto> UpdateAsync(Guid id, EventRequest request, Actor actor, CancellationToken ct = default);
    Task<EventDto> PublishAsync(Guid id, Actor actor, CancellationToken ct = default);
    Task<EventDto> CancelAsync(Guid id, Actor actor, CancellationToken ct = default);
    Task DeleteAsync(Guid id, Actor actor, CancellationToken ct = default);
    Task<IReadOnlyList<ParticipantDto>> GetParticipantsAsync(Guid id, Actor actor, CancellationToken ct = default);
}

public interface IBookingService
{
    Task<BookingDto> BookAsync(Guid eventId, Actor actor, CancellationToken ct = default);
    Task<BookingDto> CancelAsync(Guid bookingId, Actor actor, CancellationToken ct = default);
    Task<BookingDto> CheckInAsync(Guid bookingId, Actor actor, CancellationToken ct = default);
    Task<IReadOnlyList<BookingDto>> GetMyBookingsAsync(Actor actor, CancellationToken ct = default);
}

public interface IReportService
{
    Task<DashboardDto> GetDashboardAsync(Actor actor, CancellationToken ct = default);
    Task<IReadOnlyList<EventReportRow>> GetEventReportAsync(Actor actor, CancellationToken ct = default);
    Task<AttendanceReportDto> GetAttendanceAsync(Guid eventId, Actor actor, CancellationToken ct = default);
    Task<string> ExportParticipantsCsvAsync(Guid eventId, Actor actor, CancellationToken ct = default);
}

public interface IBackgroundJobService
{
    /// <summary>Sends 24h reminders and marks finished events as completed.</summary>
    Task RunAsync(CancellationToken ct = default);
}
