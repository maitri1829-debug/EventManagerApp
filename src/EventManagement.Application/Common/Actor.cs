namespace EventManagement.Application.Common;

/// <summary>The authenticated caller, extracted from the JWT by the API layer.</summary>
public sealed record Actor(string UserId, string Role)
{
    public bool IsAdmin => Role == Roles.SuperAdmin;
    public bool IsOrganiser => Role == Roles.Organiser;
    public bool CanManageEvents => IsAdmin || IsOrganiser;

    /// <summary>Admins manage every event; organisers only their own.</summary>
    public bool Manages(Event ev) => IsAdmin || (IsOrganiser && ev.OrganiserId == UserId);
}
