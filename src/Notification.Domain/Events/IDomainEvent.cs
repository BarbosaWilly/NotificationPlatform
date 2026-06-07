namespace Notification.Domain.Events;

/// <summary>
/// Marker interface for domain events. The Application layer maps
/// these to MediatR notifications, but the Domain itself stays
/// transport-agnostic so we can swap buses without churn.
/// </summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}
