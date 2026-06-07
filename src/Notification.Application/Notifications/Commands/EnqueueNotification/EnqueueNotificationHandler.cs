using MediatR;
using Microsoft.Extensions.Logging;
using Notification.Application.Common;
using Notification.Application.Messaging;
using Notification.Domain.Abstractions;
using Notification.Domain.Entities;
using Notification.Domain.Events;
using NotificationEntity = Notification.Domain.Entities.Notification;

namespace Notification.Application.Notifications.Commands.EnqueueNotification;

public sealed class EnqueueNotificationHandler
    : IRequestHandler<EnqueueNotificationCommand, Result<EnqueueNotificationResponse>>
{
    private readonly INotificationRepository _repository;
    private readonly IMessagePublisher _publisher;
    private readonly IPublisher _domainEvents;
    private readonly ILogger<EnqueueNotificationHandler> _logger;
    private readonly TimeProvider _clock;

    public EnqueueNotificationHandler(
        INotificationRepository repository,
        IMessagePublisher publisher,
        IPublisher domainEvents,
        ILogger<EnqueueNotificationHandler> logger,
        TimeProvider clock)
    {
        _repository = repository;
        _publisher = publisher;
        _domainEvents = domainEvents;
        _logger = logger;
        _clock = clock;
    }

    public async Task<Result<EnqueueNotificationResponse>> Handle(
        EnqueueNotificationCommand request,
        CancellationToken cancellationToken)
    {
        // 1) Build the aggregate. Validators have already checked input,
        //    but the entity enforces invariants as a second line of defence.
        var attachments = request.Attachments?
            .Select(a => new Attachment(a.FileName, a.ContentType, a.S3Uri, a.SizeBytes, a.Caption))
            .ToList();

        var notification = new NotificationEntity(
            channel: request.Channel,
            destination: request.Destination,
            content: request.Content,
            tenantId: request.TenantId,
            attachments: attachments,
            correlationId: request.CorrelationId);

        notification.MarkQueued();

        // 2) Persist first so the database is the source of truth. If the
        //    Kafka publish below fails, the worker can pick this row up
        //    via a sweeper and republish.
        await _repository.AddAsync(notification, cancellationToken);

        // 3) Build the wire message and publish.
        var message = new NotificationMessage(
            notification.Id,
            notification.CorrelationId,
            notification.Channel,
            notification.Destination,
            notification.Content,
            (request.Attachments ?? Array.Empty<AttachmentPayload>()).ToList(),
            _clock.GetUtcNow(),
            Attempt: 1,
            notification.TenantId);

        var envelope = new MessageEnvelope(
            CorrelationId: notification.CorrelationId,
            TenantId: notification.TenantId);

        try
        {
            await _publisher.PublishAsync(Topics.NotificationsDispatch, message, envelope, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to publish notification {NotificationId} to Kafka; row persisted and will be retried.",
                notification.Id);
            return Result<EnqueueNotificationResponse>.Failure(
                "Failed to enqueue notification: " + ex.Message);
        }

        await _domainEvents.Publish(new NotificationQueuedEvent(
            notification.Id,
            notification.CorrelationId,
            notification.Channel,
            notification.Destination), cancellationToken);

        _logger.LogInformation(
            "Notification {NotificationId} enqueued for {Channel} -> {Destination}",
            notification.Id, notification.Channel, notification.Destination);

        return Result<EnqueueNotificationResponse>.Success(
            new EnqueueNotificationResponse(notification.Id, notification.CorrelationId, message));
    }
}
