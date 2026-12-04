using System.Text;
using EventManagement.Api.Extensions;

namespace EventManagement.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = Roles.AdminOrOrganiser)]
public class ReportsController(IReportService reports) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardDto>> Dashboard(CancellationToken ct)
        => Ok(await reports.GetDashboardAsync(User.ToActor(), ct));

    [HttpGet("events")]
    public async Task<ActionResult<IReadOnlyList<EventReportRow>>> Events(CancellationToken ct)
        => Ok(await reports.GetEventReportAsync(User.ToActor(), ct));

    [HttpGet("events/{id:guid}/attendance")]
    public async Task<ActionResult<AttendanceReportDto>> Attendance(Guid id, CancellationToken ct)
        => Ok(await reports.GetAttendanceAsync(id, User.ToActor(), ct));

    [HttpGet("events/{id:guid}/participants.csv")]
    public async Task<IActionResult> ParticipantsCsv(Guid id, CancellationToken ct)
    {
        var csv = await reports.ExportParticipantsCsvAsync(id, User.ToActor(), ct);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", $"participants-{id:N}.csv");
    }
}
