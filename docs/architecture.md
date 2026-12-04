# Architecture notes

## Layers

| Layer | Responsibility | Depends on |
|---|---|---|
| **Domain** | `Event` and `Booking` entities with their invariants (state transitions, capacity > 0, end > start...). `Roles`, enums. | nothing |
| **Application** | Use-case services (`EventService`, `BookingService`, `ReportService`, `AuthService`, `UserService`, `BackgroundJobService`), DTOs, and the *interfaces* the outside world must implement (`IEventRepository`, `IBookingRepository`, `IUnitOfWork`, `IIdentityService`, `ITokenService`, `INotificationService`). | Domain |
| **Infrastructure** | EF Core `AppDbContext` (Identity + domain), repositories, `UnitOfWork`, `IdentityService` (wraps `UserManager`), `JwtTokenService`, seeding, hosted background job. | Application |
| **Api** | Controllers (thin), JWT bearer setup, exception -> ProblemDetails middleware, Swagger, health checks, static SPA. Composition root. | all |

Business logic never touches EF or HTTP types, so it is unit-tested against the real repositories on an in-memory database with fake identity/notification services.

## Authentication & authorisation

* ASP.NET Core Identity stores users/roles (password hashing, lockout, reset tokens).
* Login returns a signed JWT (HS256) with `NameIdentifier`, `Name`, `Email`, `Role`. The key comes from configuration (`Jwt:Key`), the app refuses to start without a 32+ char key.
* **Secure by default:** a fallback authorization policy requires an authenticated user on every endpoint; only register/login/forgot/reset/health are `[AllowAnonymous]`.
* Role checks happen twice: `[Authorize(Roles=...)]` on controllers *and* ownership checks in the services (`Actor.Manages(event)`) - an organiser can only touch their own events, a Super Admin everything.
* Public registration only ever creates **Participants**; a Super Admin creates organisers/admins.

## Booking & capacity (the tricky part)

1. Booking loads the event, checks `Published && start in future`, rejects duplicates, counts confirmed seats and creates a `Confirmed` or `Waitlisted` booking.
2. **No overbooking under concurrency:** every booking/cancellation "touches" the event row (`Version` is an EF concurrency token). Two simultaneous bookings of the last seat -> one `DbUpdateConcurrencyException` -> `UnitOfWork` converts it to `ConcurrencyConflictException` -> `BookingService` resets the change tracker and retries (max 3), now seeing the true seat count.
3. **No duplicates in the database:** unique filtered index on `(EventId, UserId) WHERE Status <> 'Cancelled'`. Cancelled bookings stay as history, so a user can re-book.
4. Cancelling a confirmed booking promotes the longest-waiting waitlisted person; increasing an event's capacity promotes as many as there are new seats; cancelling an event cancels every active booking.

## Other decisions

* **Statuses as strings** in the DB (readable) and JSON (via `JsonStringEnumConverter`).
* **UTC everywhere**; an EF value converter marks DateTimes as UTC when read so JSON carries `Z` and browsers localise correctly.
* **Notifications** go through `UserNotifier`, which never lets an e-mail failure break a booking. Default sender logs the message.
* **Background job** (hosted service, every 15 min): 24-hour reminders (marked before sending, so no duplicates) and flipping finished events to `Completed`.
* **Errors**: one middleware maps exceptions to RFC 7807 problem details (400 validation, 401, 403, 404, 409 conflict, 500 without leaking internals).
* **CSV export** neutralises spreadsheet formula injection (`=`, `+`, `-`, `@` prefixes).
* **Observability**: `/health` (includes DB check), Application Insights when a connection string is configured, structured logging.
