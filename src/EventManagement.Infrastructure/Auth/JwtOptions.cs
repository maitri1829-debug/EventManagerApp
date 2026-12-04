namespace EventManagement.Infrastructure.Auth;

public class JwtOptions
{
    public string Issuer { get; set; } = "EventManagement";
    public string Audience { get; set; } = "EventManagement.Client";
    /// <summary>Signing key (min 32 chars). Never commit a real one - use user-secrets / App Settings / Key Vault.</summary>
    public string Key { get; set; } = "";
    public int ExpiryMinutes { get; set; } = 60;
}
