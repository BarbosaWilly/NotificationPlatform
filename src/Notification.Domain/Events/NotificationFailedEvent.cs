using Notification.Domain.Enums;

namespace Notification.Domain.Events;

public sealed record NotificationFailedEvent(
    Guid NotificationId,
    string CorrelationId,
    NotificationChannel Channel,
    string Error,
    bool DeadLettered) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
}
