using MediatR;
using Notification.Application.Common;
using Notification.Application.Messaging;
using Notification.Domain.Enums;

namespace Notification.Application.Notifications.Commands.EnqueueNotification;

/// <summary>
/// Public entry point: a caller asks the platform to deliver a
/// notification. The handler validates input, persists the aggregate,
/// publishes a message to Kafka, and returns a tracking id.
/// </summary>
public sealed record EnqueueNotificationCommand(
    NotificationChannel Channel,
    string Destination,
    string Content,
    IReadOnlyList<AttachmentPayload>? Attachments = null,
    string? TenantId = null,
    string? CorrelationId = null) : IRequest<Result<EnqueueNotificationResponse>>;

public sealed record EnqueueNotificationResponse(
    Guid NotificationId,
    string CorrelationId,
    NotificationMessage Message);
