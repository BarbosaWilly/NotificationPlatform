namespace Notification.Application.Messaging;

/// <summary>
/// Single source of truth for Kafka topic names. Configured values can
/// override these defaults; we just don't want magic strings scattered
/// across the codebase.
/// </summary>
public static class Topics
{
    public const string NotificationsInbound = "notifications.inbound";
    public const string NotificationsDispatch = "notifications.dispatch";
    public const string NotificationsDlq = "notifications.dlq";
}
