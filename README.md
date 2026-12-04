# XYZ Events - Event Management System

Full-stack **.NET 8** application that replaces XYZ Events Pvt Ltd's Excel / e-mail / Teams registration process with a secure, role-based platform: events, bookings with **capacity control + waitlist**, and reports.

| Capstone requirement | Where it lives |
|---|---|
| Roles: Super Admin / Event Organiser / Participant | ASP.NET Core Identity roles, enforced on every endpoint (`Roles.cs`, `[Authorize(Roles=...)]`, fallback policy = authenticated) |
| Secure login (JWT) | `AuthController`, `JwtTokenService`, JwtBearer validation in `Program.cs`, lockout after 5 failed attempts |
| Create / edit / publish / manage events | `EventService`, `EventsController` (Draft -> Published -> Cancelled / Completed) |
| Register, cancel, history, **capacity control** | `BookingService` (confirmed / waitlisted / cancelled, auto-promotion, optimistic concurrency + unique index = no overbooking, no duplicates) |
| Reports / dashboard | `ReportService`, `ReportsController`, dashboard page, CSV export |
| GitHub + Actions CI/CD | `.github/workflows/ci.yml`, `deploy.yml` |
| Azure deployment | `docs/azure-deployment.md` (App Service + Azure SQL, free tier) |

## Architecture (Clean Architecture)

```
src/
  EventManagement.Domain          entities + business rules (Event, Booking), enums, roles - no dependencies
  EventManagement.Application     use-cases/services, DTOs, interfaces (repositories, identity, notifications)
  EventManagement.Infrastructure  EF Core + SQL Server, Identity, JWT, repositories, unit of work, seeding, background job
  EventManagement.Api             ASP.NET Core Web API + the SPA (wwwroot), Swagger, health check, error middleware
tests/
  EventManagement.Tests           xUnit: domain, services (real repos on in-memory DB), HTTP integration tests
```

Dependencies point inwards: `Api -> Infrastructure -> Application -> Domain`. Details and design decisions: [docs/architecture.md](docs/architecture.md).

## Run it locally

Prerequisites: [.NET 8 SDK](https://dotnet.microsoft.com/download). Pick one:

**A. Zero setup (in-memory database - data resets on restart)**
```bash
cd src/EventManagement.Api
dotnet run --launch-profile EventManagement.Api -- --Database:UseInMemory=true
```

**B. SQL Server LocalDB (Windows) - default in `appsettings.Development.json`**
```bash
dotnet run --project src/EventManagement.Api
```

**C. Docker (app + SQL Server)**
```bash
docker compose up --build        # http://localhost:8080
```

Open the URL printed in the console (`https://localhost:7080`). Swagger UI: `/swagger`. Health: `/health`.

### Demo accounts (Development / demo seed only)

| Role | Email | Password |
|---|---|---|
| Super Admin | admin@xyzevents.com | Admin@12345 |
| Event Organiser | organiser@xyzevents.com | Organiser@123 |
| Participant | participant@xyzevents.com | Participant@123 |

These come from `appsettings.Development.json` / docker-compose and exist for local demos only. In Azure, set your own `Seed__AdminEmail` / `Seed__AdminPassword` as App Settings.

### Database migrations

The app calls `Migrate()` on startup when migrations exist, otherwise `EnsureCreated()`. Generate the initial migration once and commit it (required before deploying to Azure SQL):

```bash
dotnet tool restore
dotnet ef migrations add InitialCreate -p src/EventManagement.Infrastructure -s src/EventManagement.Api -o Persistence/Migrations
```

> If you already ran the app against a database created by `EnsureCreated()`, drop that database before switching to migrations.

### Secrets

Nothing sensitive is committed. Locally use user-secrets; in Azure use App Settings / Key Vault:

```bash
dotnet user-secrets --project src/EventManagement.Api set "Jwt:Key" "<random string, 32+ chars>"
```

## Tests

```bash
dotnet test
```

Covers domain rules, event & booking workflows (capacity, waitlist promotion, duplicates, permissions, reminders), reports and CSV safety, plus HTTP-level tests through the real JWT pipeline.

## API overview

| Area | Endpoints | Access |
|---|---|---|
| Auth | `POST /api/auth/register \| login \| forgot-password \| reset-password`, `GET/PUT /api/auth/me`, `POST /api/auth/change-password` | public (register/login/reset), signed-in |
| Events | `GET /api/events`, `GET /api/events/{id}` | any signed-in user (participants see published only) |
| | `POST /api/events`, `PUT /api/events/{id}`, `POST /api/events/{id}/publish \| cancel`, `DELETE /api/events/{id}`, `GET /api/events/{id}/participants` | organiser (own events) / admin |
| Bookings | `POST /api/bookings`, `GET /api/bookings/my`, `DELETE /api/bookings/{id}` | signed-in (own); organiser/admin can cancel for their events |
| | `POST /api/bookings/{id}/check-in` | organiser / admin |
| Reports | `GET /api/reports/dashboard \| events`, `GET /api/reports/events/{id}/attendance \| participants.csv` | organiser (own) / admin (all) |
| Users | `GET/POST /api/users`, `PUT /api/users/{id}/role \| status` | Super Admin |

## CI/CD & Azure

* **CI** (`ci.yml`): restore -> build Release -> test (+coverage artifact) -> publish artifact, on every push/PR. Fails on test failure.
* **CD** (`deploy.yml`): on merge to `main`, build + test, then deploy to Azure App Service (`production` environment, publish profile in a repository secret).
* Step-by-step Azure setup with `az` commands: [docs/azure-deployment.md](docs/azure-deployment.md).

## Suggested Git workflow

`main` (deployable) <- `develop` <- `feature/<short-name>` branches, merged through pull requests (template included). Small commits with clear messages, e.g. `feat(booking): promote waitlist on cancellation`.

## Notes / possible extensions

* E-mails are written to the log (`LoggingNotificationService`); swap in SMTP/SendGrid/Azure Communication Services by implementing `INotificationService`.
* JWTs are valid until they expire (60 min); a disabled user is blocked at the next login.
* The SPA is plain JavaScript served by the API (single deployment). It talks only to `/api`, so it can be replaced by Angular/React/Blazor without backend changes.
