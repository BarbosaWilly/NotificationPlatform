using MediatR;
using Microsoft.Extensions.Logging;
using Notification.Application.Messaging;
using Notification.Application.Notifications.Commands.RecordDelivery;
using Notification.Domain.Abstractions;
using Notification.Infrastructure.Channels;
using Notification.Infrastructure.Messaging;

namespace Notification.Worker.Consumers;

/// <summary>
/// Bridges a Kafka <see cref="NotificationMessage"/> to a channel
/// adapter and persists the outcome. Encapsulates the retry
/// bookkeeping so the consumer loop stays simple.
/// </summary>
public sealed class DispatchHandler : IMessageHandler<NotificationMessage>
{
    private const int MaxAttempts = 5;

    private readonly ChannelRouter _router;
    private readonly IMediator _mediator;
    private readonly DeadLetterPublisher _dlq;
    private readonly IMessagePublisher _publisher;
    private readonly ILogger<DispatchHandler> _logger;

    public DispatchHandler(
        ChannelRouter router,
        IMediator mediator,
        DeadLetterPublisher dlq,
        IMessagePublisher publisher,
        ILogger<DispatchHandler> logger)
    {
        _router = router;
        _mediator = mediator;
        _dlq = dlq;
        _publisher = publisher;
        _logger = logger;
    }

    public async Task<MessageHandlerOutcome> HandleAsync(
        NotificationMessage message, MessageEnvelope envelope, CancellationToken ct)
    {
        var attempt = message.Attempt;
        try
        {
            var adapter = _router.Resolve(message.Channel);
            var channelRequest = new ChannelDeliveryRequest(
                message.NotificationId,
                message.CorrelationId,
                message.Destination,
                message.Content,
                message.Attachments
                    .Select(a => new ChannelAttachment(
                        a.FileName, a.ContentType, a.S3Uri, a.SizeBytes, a.Caption))
                    .ToList());

            var result = await adapter.SendAsync(channelRequest, ct);
            if (result.Success)
            {
                await RecordOutcome(message, result.ProviderMessageId, DeliveryOutcome.Sent, null, ct);
                return MessageHandlerOutcome.Success;
            }

            if (result.ShouldDeadLetter || attempt >= MaxAttempts)
            {
                await _dlq.SendAsync(message, envelope, result.Error ?? "Unknown", ct);
                await RecordOutcome(message, null, DeliveryOutcome.DeadLettered, result.Error, ct);
                return MessageHandlerOutcome.Success;
            }

            await RepublishWithBackoff(message, envelope, result.Error ?? "Unknown", attempt, ct);
            await RecordOutcome(message, null, DeliveryOutcome.Failed, result.Error, ct);
            return MessageHandlerOutcome.Success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error in dispatch handler.");
            if (attempt >= MaxAttempts)
            {
                await _dlq.SendAsync(message, envelope, ex.Message, ct);
                await RecordOutcome(message, null, DeliveryOutcome.DeadLettered, ex.Message, ct);
                return MessageHandlerOutcome.Success;
            }

            await RepublishWithBackoff(message, envelope, ex.Message, attempt, ct);
            await RecordOutcome(message, null, DeliveryOutcome.Failed, ex.Message, ct);
            return MessageHandlerOutcome.Success;
        }
    }

    private async Task RepublishWithBackoff(
        NotificationMessage original, MessageEnvelope envelope, string error, int attempt, CancellationToken ct)
    {
        var backoff = TimeSpan.FromMilliseconds(Math.Min(30_000, 200 * Math.Pow(2, attempt)));
        _logger.LogWarning(
            "Dispatch attempt {Attempt} failed: {Error}. Retrying in {BackoffMs} ms.",
            attempt, error, backoff.TotalMilliseconds);

        await Task.Delay(backoff, ct);

        var nextAttempt = original with { Attempt = attempt + 1 };
        var retryEnvelope = envelope with
        {
            Headers = new Dictionary<string, string>(envelope.Headers ?? new Dictionary<string, string>())
            {
                ["x-retry-reason"] = error,
                ["x-attempt"] = attempt.ToString()
            }
        };

        await _publisher.PublishAsync(Topics.NotificationsDispatch, nextAttempt, retryEnvelope, ct);
    }

    private async Task RecordOutcome(
        NotificationMessage message, string? providerMessageId, DeliveryOutcome outcome, string? error, CancellationToken ct)
    {
        var cmd = new RecordDeliveryCommand(message.NotificationId, outcome, providerMessageId, error);
        var result = await _mediator.Send(cmd, ct);
        if (!result.IsSuccess)
            _logger.LogWarning("Failed to record outcome for {NotificationId}: {Error}",
                message.NotificationId, result.Error);
    }
}
