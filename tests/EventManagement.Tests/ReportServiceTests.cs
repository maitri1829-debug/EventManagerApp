namespace EventManagement.Tests;

public class ReportServiceTests
{
    [Fact]
    public async Task Participants_cannot_see_reports()
    {
        using var h = new Harness();
        await Assert.ThrowsAsync<ForbiddenException>(() => h.Reports.GetDashboardAsync(h.Participant("p1")));
    }

    [Fact]
    public async Task Dashboard_counts_events_and_bookings()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync(capacity: 2);
        await h.Events.CreateAsync(h.NewEventRequest(), h.Organiser); // a draft
        var p1 = h.Participant("p1");
        var p2 = h.Participant("p2");
        var p3 = h.Participant("p3");
        var b1 = await h.Bookings.BookAsync(ev.Id, p1);
        await h.Bookings.BookAsync(ev.Id, p2);
        await h.Bookings.BookAsync(ev.Id, p3); // waitlisted
        await h.Bookings.CheckInAsync(b1.Id, h.Organiser);

        var d = await h.Reports.GetDashboardAsync(h.Organiser);

        Assert.Equal(2, d.TotalEvents);
        Assert.Equal(1, d.PublishedEvents);
        Assert.Equal(1, d.DraftEvents);
        Assert.Equal(2, d.TotalConfirmed);
        Assert.Equal(1, d.TotalWaitlisted);
        Assert.Equal(1, d.TotalCheckedIn);
        Assert.Equal(100, d.AverageFillRatePercent);
        Assert.Null(d.TotalUsers); // organisers do not see system-wide user counts
    }

    [Fact]
    public async Task Organiser_reports_are_scoped_to_own_events_while_admin_sees_all()
    {
        using var h = new Harness();
        await h.Events.CreateAsync(h.NewEventRequest(), h.Organiser);
        await h.Events.CreateAsync(h.NewEventRequest(), h.OtherOrganiser);

        Assert.Single(await h.Reports.GetEventReportAsync(h.Organiser));
        Assert.Equal(2, (await h.Reports.GetEventReportAsync(h.Admin)).Count);
        Assert.NotNull((await h.Reports.GetDashboardAsync(h.Admin)).TotalUsers);
    }

    [Fact]
    public async Task Attendance_report_is_limited_to_the_organisers_own_event()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync();
        await Assert.ThrowsAsync<ForbiddenException>(() => h.Reports.GetAttendanceAsync(ev.Id, h.OtherOrganiser));
        var report = await h.Reports.GetAttendanceAsync(ev.Id, h.Organiser);
        Assert.Empty(report.Participants);
    }

    [Fact]
    public async Task Csv_export_escapes_values_and_blocks_formula_injection()
    {
        using var h = new Harness();
        var ev = await h.PublishedEventAsync();
        var evil = h.Participant("evil");
        h.Identity.Users["evil"] = new UserDto("evil", "=HYPERLINK(\"x\")", "evil@test.local", null, Roles.Participant, true);
        await h.Bookings.BookAsync(ev.Id, evil);

        var csv = await h.Reports.ExportParticipantsCsvAsync(ev.Id, h.Organiser);

        Assert.Contains("Name,Email,Status", csv);
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\")\"", csv);
    }
}
