using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Notification.Domain.Abstractions;
using Notification.Infrastructure.Options;

namespace Notification.Infrastructure.Messaging;

/// <summary>
/// Confluent.Kafka-backed implementation of <see cref="IMessagePublisher"/>.
/// Each call produces a single record. Headers carry the correlation
/// id and tenant id so downstream consumers and tools (kcat, AKHQ)
/// can trace a payload across the bus.
/// </summary>
public sealed class KafkaMessagePublisher : IMessagePublisher, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IProducer<string, string> _producer;
    private readonly ILogger<KafkaMessagePublisher> _logger;

    public KafkaMessagePublisher(
        IOptions<KafkaOptions> options,
        ILogger<KafkaMessagePublisher> logger)
    {
        var cfg = options.Value;
        var producerConfig = new ProducerConfig
        {
            BootstrapServers = cfg.BootstrapServers,
            ClientId = "notification-producer",
            Acks = Acks.All,
            EnableIdempotence = true,
            MessageTimeoutMs = cfg.MessageTimeoutMs,
            RequestTimeoutMs = cfg.RequestTimeoutMs,
            CompressionType = CompressionType.Lz4,
            LingerMs = 5,
            SecurityProtocol = ParseSecurityProtocol(cfg.SecurityProtocol)
        };

        if (!string.IsNullOrWhiteSpace(cfg.SaslMechanism))
        {
            producerConfig.SaslMechanism = ParseSaslMechanism(cfg.SaslMechanism!);
            producerConfig.SaslUsername = cfg.SaslUsername;
            producerConfig.SaslPassword = cfg.SaslPassword;
        }

        _logger = logger;

        _producer = new ProducerBuilder<string, string>(producerConfig)
            .SetErrorHandler((_, e) => _logger?.LogError(
                "Kafka producer error: {Code} - {Reason}", e.Code, e.Reason))
            .Build();
    }

    public async Task PublishAsync<T>(
        string topic,
        T message,
        MessageEnvelope? envelope = null,
        CancellationToken ct = default) where T : class
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions);
        var key = DeriveKey(envelope, message);

        var headers = new Headers
        {
            { "content-type", Encoding.UTF8.GetBytes("application/json") },
            { "schema", Encoding.UTF8.GetBytes("notification-message@1.0") }
        };
        if (!string.IsNullOrWhiteSpace(envelope?.CorrelationId))
            headers.Add("x-correlation-id", Encoding.UTF8.GetBytes(envelope.CorrelationId!));
        if (!string.IsNullOrWhiteSpace(envelope?.TenantId))
            headers.Add("x-tenant-id", Encoding.UTF8.GetBytes(envelope.TenantId!));
        if (envelope?.Headers is not null)
        {
            foreach (var (k, v) in envelope.Headers)
                headers.Add(k, Encoding.UTF8.GetBytes(v));
        }

        var msg = new Message<string, string>
        {
            Key = key,
            Value = Encoding.UTF8.GetString(payload),
            Headers = headers,
            Timestamp = new Timestamp(DateTimeOffset.UtcNow)
        };

        var result = await _producer.ProduceAsync(topic, msg, ct);
        _logger.LogDebug(
            "Produced {Bytes} bytes to {TopicPartitionOffset} (key={Key})",
            payload.Length, result.TopicPartitionOffset, key);
    }

    private static string DeriveKey(MessageEnvelope? envelope, object message)
    {
        // Tenant id and destination are good partition keys: they keep
        // ordered processing per-recipient while still spreading load.
        if (envelope?.TenantId is { Length: > 0 } tenant)
            return tenant;
        var prop = message.GetType().GetProperty("Destination");
        return prop?.GetValue(message)?.ToString() ?? Guid.NewGuid().ToString("N");
    }

    private static SecurityProtocol ParseSecurityProtocol(string value) =>
        value?.ToLowerInvariant() switch
        {
            "ssl" or "tls" => SecurityProtocol.Ssl,
            "sasl_plaintext" => SecurityProtocol.SaslPlaintext,
            "sasl_ssl" => SecurityProtocol.SaslSsl,
            _ => SecurityProtocol.Plaintext
        };

    private static SaslMechanism ParseSaslMechanism(string value) =>
        value?.ToLowerInvariant() switch
        {
            "plain" => SaslMechanism.Plain,
            "scram-sha-256" => SaslMechanism.ScramSha256,
            "scram-sha-512" => SaslMechanism.ScramSha512,
            _ => SaslMechanism.Plain
        };

    public void Dispose()
    {
        try
        {
            _producer.Flush(TimeSpan.FromSeconds(5));
        }
        catch
        {
            // best-effort flush during shutdown
        }
        _producer.Dispose();
    }
}
