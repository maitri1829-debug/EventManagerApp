using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
namespace EventManagement.Tests;

/// <summary>End-to-end smoke tests through the real HTTP pipeline (JWT, roles, middleware) on an in-memory database.</summary>
public class ApiIntegrationTests : IClassFixture<ApiIntegrationTests.Factory>
{
    public class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development"); // dev admin + demo data are seeded from appsettings.Development.json
            builder.UseSetting("Database:UseInMemory", "true");
            builder.UseSetting("Database:InMemoryName", "api-tests-" + Guid.NewGuid());
        }
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly Factory _factory;

    public ApiIntegrationTests(Factory factory) => _factory = factory;

    private async Task<HttpClient> ClientForAsync(string email, string password)
    {
        var client = _factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        res.EnsureSuccessStatusCode();
        var auth = (await res.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    [Fact]
    public async Task Endpoints_require_a_token()
    {
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/events")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/reports/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Health_endpoint_is_public()
    {
        var res = await _factory.CreateClient().GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_is_rejected()
    {
        var res = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = "admin@xyzevents.com", password = "nope" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Registration_creates_a_participant_who_cannot_use_organiser_or_admin_endpoints()
    {
        var client = _factory.CreateClient();
        var reg = await client.PostAsJsonAsync("/api/auth/register",
            new { fullName = "New Person", email = "new.person@test.local", password = "Passw0rdX" });
        reg.EnsureSuccessStatusCode();
        var auth = (await reg.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        Assert.Equal(Roles.Participant, auth.User.Role);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/reports/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/events", new { })).StatusCode);
    }

    [Fact]
    public async Task Full_journey_organiser_publishes_participant_books_and_cancels()
    {
        var organiser = await ClientForAsync("organiser@xyzevents.com", "Organiser@123");
        var participant = await ClientForAsync("participant@xyzevents.com", "Participant@123");

        // organiser creates + publishes an event
        var create = await organiser.PostAsJsonAsync("/api/events", new
        {
            title = "Integration Event", description = "from a test", category = "Workshop", venue = "Lab",
            startUtc = DateTime.UtcNow.AddDays(10), endUtc = DateTime.UtcNow.AddDays(10).AddHours(2), capacity = 1
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var ev = (await create.Content.ReadFromJsonAsync<EventDto>(Json))!;
        Assert.Equal(EventStatus.Draft, ev.Status);
        (await organiser.PostAsync($"/api/events/{ev.Id}/publish", null)).EnsureSuccessStatusCode();

        // participant books -> confirmed; a second booking attempt conflicts
        var book = await participant.PostAsJsonAsync("/api/bookings", new { eventId = ev.Id });
        Assert.Equal(HttpStatusCode.Created, book.StatusCode);
        var booking = (await book.Content.ReadFromJsonAsync<BookingDto>(Json))!;
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await participant.PostAsJsonAsync("/api/bookings", new { eventId = ev.Id })).StatusCode);

        // organiser sees the participant, then the participant cancels
        var list = await organiser.GetFromJsonAsync<List<ParticipantDto>>($"/api/events/{ev.Id}/participants", Json);
        Assert.Single(list!);
        Assert.Equal(HttpStatusCode.OK, (await participant.DeleteAsync($"/api/bookings/{booking.Id}")).StatusCode);

        var history = await participant.GetFromJsonAsync<List<BookingDto>>("/api/bookings/my", Json);
        Assert.Contains(history!, b => b.Id == booking.Id && b.Status == BookingStatus.Cancelled);

        // dashboard works for the organiser
        var dash = await organiser.GetFromJsonAsync<DashboardDto>("/api/reports/dashboard", Json);
        Assert.True(dash!.TotalEvents >= 1);
    }
}
