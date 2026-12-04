namespace EventManagement.Domain.Constants;

public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Organiser = "EventOrganiser";
    public const string Participant = "Participant";

    /// <summary>Comma separated list usable in [Authorize(Roles = ...)].</summary>
    public const string AdminOrOrganiser = SuperAdmin + "," + Organiser;

    public static readonly string[] All = { SuperAdmin, Organiser, Participant };
}
