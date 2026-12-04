using EventManagement.Infrastructure.Auth;
using EventManagement.Infrastructure.BackgroundJobs;
using EventManagement.Infrastructure.Identity;
using EventManagement.Infrastructure.Notifications;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventManagement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<AppDbContext>(options =>
        {
            if (config.GetValue<bool>("Database:UseInMemory"))
            {
                // Handy for a quick demo or tests: no SQL Server needed.
                options.UseInMemoryDatabase(config["Database:InMemoryName"] ?? "EventManagementDb");
            }
            else
            {
                var cs = config.GetConnectionString("DefaultConnection");
                if (string.IsNullOrWhiteSpace(cs))
                    throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured (or set Database:UseInMemory=true for a demo).");
                options.UseSqlServer(cs, sql => sql.EnableRetryOnFailure());
            }
        });

        services.AddIdentityCore<ApplicationUser>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireUppercase = true;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
                o.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders(); // needed for password-reset tokens

        services.Configure<JwtOptions>(config.GetSection("Jwt"));

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<INotificationService, LoggingNotificationService>();
        services.AddHostedService<BackgroundJobHostedService>();

        return services;
    }
}
