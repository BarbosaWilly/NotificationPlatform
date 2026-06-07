namespace Notification.Domain.Enums;

/// <summary>
/// Supported delivery channels for outbound notifications.
/// Designed to be extensible — additional channels (SMS, Email, Push)
/// can be added without breaking existing data.
/// </summary>
public enum NotificationChannel
{
    Unknown = 0,
    WhatsApp = 1,
    Telegram = 2
}
