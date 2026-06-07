using System.Text;
using Microsoft.Extensions.Logging;
using Notification.Application.Messaging;
using Notification.Domain.Abstractions;

namespace Notification.Infrastructure.Messaging;

/// <summary>
/// Forwards messages that exhausted retries to the dead-letter topic
/// with enough context for an operator (or a re-drive tool) to
/// investigate: the original envelope, the error, and the timestamp.
/// </summary>
public sealed class DeadLetterPublisher
{
    private readonly IMessagePublisher _publisher;
    private readonly ILogger<DeadLetterPublisher> _logger;

    public DeadLetterPublisher(IMessagePublisher publisher, ILogger<DeadLetterPublisher> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public async Task SendAsync<T>(
        T message,
        MessageEnvelope envelope,
        string reason,
        CancellationToken ct = default) where T : class
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["x-dlq-reason"] = reason,
            ["x-dlq-source-topic"] = Topics.NotificationsDispatch,
            ["x-dlq-timestamp"] = DateTimeOffset.UtcNow.ToString("O")
        };
        if (envelope.Headers is not null)
        {
            foreach (var (k, v) in envelope.Headers)
                headers.TryAdd(k, v);
        }

        var enriched = new MessageEnvelope(
            CorrelationId: envelope.CorrelationId,
            TenantId: envelope.TenantId,
            Headers: headers);

        await _publisher.PublishAsync(Topics.NotificationsDlq, message, enriched, ct);
        _logger.LogError(
            "Notification sent to DLQ ({Reason}). Correlation={Correlation}",
            reason, envelope.CorrelationId);
    }
}
