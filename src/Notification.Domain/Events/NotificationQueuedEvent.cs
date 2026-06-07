using Notification.Domain.Enums;

namespace Notification.Domain.Events;

public sealed record NotificationQueuedEvent(
    Guid NotificationId,
    string CorrelationId,
    NotificationChannel Channel,
    string Destination) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
}
