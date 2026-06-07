using Notification.Domain.Enums;

namespace Notification.Domain.Events;

public sealed record NotificationDeliveredEvent(
    Guid NotificationId,
    string CorrelationId,
    NotificationChannel Channel) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
}
