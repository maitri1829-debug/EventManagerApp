using EventManagement.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Persistence;

public static class DbInitializer
{
    /// <summary>Creates/migrates the database, seeds roles, the Super Admin and (optionally) demo data.</summary>
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration config, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");
        var db = sp.GetRequiredService<AppDbContext>();

        if (db.Database.IsRelational() && db.Database.GetMigrations().Any())
            await db.Database.MigrateAsync(ct);
        else
            await db.Database.EnsureCreatedAsync(ct); // no migrations committed yet (or in-memory provider)

        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));

        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var now = sp.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;

        var adminEmail = config["Seed:AdminEmail"];
        var adminPassword = config["Seed:AdminPassword"];
        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            await EnsureUserAsync(userManager, adminEmail, config["Seed:AdminName"] ?? "Super Admin", adminPassword, Roles.SuperAdmin, now, logger);
        }
        else
        {
            logger.LogWarning("Seed:AdminEmail / Seed:AdminPassword not configured - no Super Admin was created.");
        }

        if (config.GetValue<bool>("Seed:DemoData"))
            await SeedDemoDataAsync(db, userManager, now, logger, ct);
    }

    private static async Task<ApplicationUser?> EnsureUserAsync(UserManager<ApplicationUser> users, string email, string name,
        string password, string role, DateTime now, ILogger logger)
    {
        var existing = await users.FindByEmailAsync(email);
        if (existing is not null) return existing;

        var user = new ApplicationUser { UserName = email, Email = email, FullName = name, EmailConfirmed = true, IsActive = true, CreatedUtc = now };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            logger.LogError("Could not seed user {Email}: {Errors}", email, string.Join("; ", result.Errors.Select(e => e.Description)));
            return null;
        }
        await users.AddToRoleAsync(user, role);
        return user;
    }

    private static async Task SeedDemoDataAsync(AppDbContext db, UserManager<ApplicationUser> users, DateTime now, ILogger logger, CancellationToken ct)
    {
        var organiser = await EnsureUserAsync(users, "organiser@xyzevents.com", "Olivia Organiser", "Organiser@123", Roles.Organiser, now, logger);
        await EnsureUserAsync(users, "participant@xyzevents.com", "Pat Participant", "Participant@123", Roles.Participant, now, logger);
        if (organiser is null || await db.Events.AnyAsync(ct)) return;

        Event Make(string title, string desc, EventCategory cat, string venue, int days, int hours, int capacity, bool publish)
        {
            var start = now.Date.AddDays(days).AddHours(9 + hours);
            var ev = new Event(title, desc, cat, venue, start, start.AddHours(3), capacity, organiser.Id, now);
            if (publish) ev.Publish(now);
            return ev;
        }

        db.Events.AddRange(
            Make("Annual .NET Tech Conference", "Keynotes and sessions on ASP.NET Core, Azure and cloud-native design.", EventCategory.Conference, "Convention Centre, Bhopal", 14, 0, 200, true),
            Make("Clean Architecture Workshop", "Hands-on workshop: layering, DI and testing in .NET.", EventCategory.Workshop, "Training Room 2", 7, 1, 2, true),
            Make("Azure Fundamentals Webinar", "An introduction to App Service, Azure SQL and GitHub Actions deployments.", EventCategory.Webinar, "Online (Teams)", 3, 2, 500, true),
            Make("48-hour Internal Hackathon", "Build something useful for XYZ Events in two days.", EventCategory.Hackathon, "Innovation Lab", 30, 0, 60, false));
        await db.SaveChangesAsync(ct);
    }
}
