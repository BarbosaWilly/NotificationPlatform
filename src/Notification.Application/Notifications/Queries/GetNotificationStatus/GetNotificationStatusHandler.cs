using MediatR;
using Notification.Application.Common;
using Notification.Domain.Abstractions;

namespace Notification.Application.Notifications.Queries.GetNotificationStatus;

public sealed class GetNotificationStatusHandler
    : IRequestHandler<GetNotificationStatusQuery, Result<NotificationStatusDto>>
{
    private readonly INotificationRepository _repository;

    public GetNotificationStatusHandler(INotificationRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<NotificationStatusDto>> Handle(
        GetNotificationStatusQuery request,
        CancellationToken cancellationToken)
    {
        if (!request.NotificationId.HasValue && string.IsNullOrWhiteSpace(request.CorrelationId))
            return Result<NotificationStatusDto>.Failure("Either NotificationId or CorrelationId is required.");

        Domain.Entities.Notification? entity = null;
        if (request.NotificationId.HasValue)
            entity = await _repository.GetByIdAsync(request.NotificationId.Value, cancellationToken);
        else
            entity = await _repository.GetByCorrelationIdAsync(request.CorrelationId!, cancellationToken);

        if (entity is null)
            return Result<NotificationStatusDto>.Failure("Notification not found.");

        var dto = new NotificationStatusDto(
            entity.Id,
            entity.CorrelationId,
            entity.Channel,
            entity.Destination,
            entity.Status,
            entity.RetryCount,
            entity.LastError,
            entity.CreatedAt,
            entity.QueuedAt,
            entity.SentAt,
            entity.DeliveredAt,
            entity.Attachments
                .Select(a => new AttachmentDto(a.FileName, a.ContentType, a.S3Uri, a.SizeBytes, a.Caption))
                .ToList());

        return Result<NotificationStatusDto>.Success(dto);
    }
}
