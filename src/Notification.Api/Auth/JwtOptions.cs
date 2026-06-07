namespace Notification.Api.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Auth";

    public string? Authority { get; set; }
    public string? Audience { get; set; }
    public bool RequireHttpsMetadata { get; set; } = true;
}
