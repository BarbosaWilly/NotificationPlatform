namespace Notification.Domain.Abstractions;

/// <summary>
/// Publishes an outbound event onto the message bus. The Application
/// layer talks to this interface; Infrastructure supplies the Kafka
/// implementation.
/// </summary>
public interface IMessagePublisher
{
    Task PublishAsync<T>(string topic, T message, MessageEnvelope? envelope = null, CancellationToken ct = default)
        where T : class;
}

/// <summary>
/// Wire-level metadata used to set partition keys, trace headers, and
/// correlation context. Kept at the Domain boundary so producers do
/// not have to know about the underlying transport.
/// </summary>
public sealed record MessageEnvelope(
    string? CorrelationId = null,
    string? TenantId = null,
    IDictionary<string, string>? Headers = null);
