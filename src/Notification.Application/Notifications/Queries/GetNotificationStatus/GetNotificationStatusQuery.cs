using MediatR;
using Notification.Application.Common;

namespace Notification.Application.Notifications.Queries.GetNotificationStatus;

public sealed record GetNotificationStatusQuery(
    Guid? NotificationId = null,
    string? CorrelationId = null) : IRequest<Result<NotificationStatusDto>>;

public sealed record NotificationStatusDto(
    Guid NotificationId,
    string CorrelationId,
    Domain.Enums.NotificationChannel Channel,
    string Destination,
    Domain.Enums.NotificationStatus Status,
    int RetryCount,
    string? LastError,
    DateTimeOffset CreatedAt,
    DateTimeOffset? QueuedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? DeliveredAt,
    IReadOnlyList<AttachmentDto> Attachments);

public sealed record AttachmentDto(
    string FileName,
    string ContentType,
    string S3Uri,
    long SizeBytes,
    string? Caption);
