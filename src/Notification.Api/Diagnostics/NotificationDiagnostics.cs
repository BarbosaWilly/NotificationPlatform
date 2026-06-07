using System.Diagnostics;

namespace Notification.Api.Diagnostics;

/// <summary>
/// Centralised ActivitySource so spans created in any project share a
/// name. OpenTelemetry picks it up via <c>AddSource</c> in Program.cs.
/// </summary>
public static class NotificationDiagnostics
{
    public const string ServiceName = "NotificationPlatform";
    public static readonly ActivitySource ActivitySource = new(ServiceName, "1.0.0");
}
