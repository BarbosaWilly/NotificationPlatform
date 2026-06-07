namespace Notification.Domain.Enums;

/// <summary>
/// Lifecycle status of a notification as it traverses the pipeline:
///   Pending -> Queued -> Processing -> Sent -> Delivered
///                                  \-> Failed
///                                  \-> DeadLettered
/// </summary>
public enum NotificationStatus
{
    Pending = 0,
    Queued = 1,
    Processing = 2,
    Sent = 3,
    Delivered = 4,
    Failed = 5,
    DeadLettered = 6
}
