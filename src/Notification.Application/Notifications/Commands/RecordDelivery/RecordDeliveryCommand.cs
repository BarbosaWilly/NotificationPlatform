using MediatR;
using Notification.Application.Common;
using Notification.Domain.Enums;

namespace Notification.Application.Notifications.Commands.RecordDelivery;

public sealed record RecordDeliveryCommand(
    Guid NotificationId,
    DeliveryOutcome Outcome,
    string? ProviderMessageId = null,
    string? Error = null) : IRequest<Result<Unit>>;

public enum DeliveryOutcome
{
    Sent,
    Delivered,
    Failed,
    DeadLettered
}

public readonly record struct Unit;
