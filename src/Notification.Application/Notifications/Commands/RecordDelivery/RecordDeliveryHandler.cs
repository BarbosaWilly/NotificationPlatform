using MediatR;
using Microsoft.Extensions.Logging;
using Notification.Application.Common;
using Notification.Domain.Abstractions;
using Notification.Domain.Events;

namespace Notification.Application.Notifications.Commands.RecordDelivery;

public sealed class RecordDeliveryHandler
    : IRequestHandler<RecordDeliveryCommand, Result<Unit>>
{
    private readonly INotificationRepository _repository;
    private readonly IPublisher _domainEvents;
    private readonly ILogger<RecordDeliveryHandler> _logger;

    public RecordDeliveryHandler(
        INotificationRepository repository,
        IPublisher domainEvents,
        ILogger<RecordDeliveryHandler> logger)
    {
        _repository = repository;
        _domainEvents = domainEvents;
        _logger = logger;
    }

    public async Task<Result<Unit>> Handle(
        RecordDeliveryCommand request,
        CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.NotificationId, cancellationToken);
        if (entity is null)
            return Result<Unit>.Failure("Notification not found.");

        switch (request.Outcome)
        {
            case DeliveryOutcome.Sent:
                entity.MarkSent();
                _logger.LogInformation("Notification {NotificationId} sent via provider {ProviderMessageId}.",
                    entity.Id, request.ProviderMessageId);
                break;
            case DeliveryOutcome.Delivered:
                entity.MarkDelivered();
                await _domainEvents.Publish(new NotificationDeliveredEvent(
                    entity.Id, entity.CorrelationId, entity.Channel), cancellationToken);
                _logger.LogInformation("Notification {NotificationId} delivered.", entity.Id);
                break;
            case DeliveryOutcome.Failed:
                entity.MarkFailed(request.Error ?? "Unknown error", deadLetter: false);
                await _domainEvents.Publish(new NotificationFailedEvent(
                    entity.Id, entity.CorrelationId, entity.Channel,
                    request.Error ?? "Unknown error", DeadLettered: false), cancellationToken);
                _logger.LogWarning("Notification {NotificationId} failed: {Error}", entity.Id, request.Error);
                break;
            case DeliveryOutcome.DeadLettered:
                entity.MarkFailed(request.Error ?? "Unknown error", deadLetter: true);
                await _domainEvents.Publish(new NotificationFailedEvent(
                    entity.Id, entity.CorrelationId, entity.Channel,
                    request.Error ?? "Unknown error", DeadLettered: true), cancellationToken);
                _logger.LogError("Notification {NotificationId} dead-lettered: {Error}", entity.Id, request.Error);
                break;
            default:
                return Result<Unit>.Failure("Unsupported delivery outcome.");
        }

        await _repository.UpdateAsync(entity, cancellationToken);
        return Result<Unit>.Success(default);
    }
}
