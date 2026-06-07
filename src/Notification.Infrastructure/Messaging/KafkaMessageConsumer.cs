using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Notification.Domain.Abstractions;
using Notification.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Notification.Infrastructure.Messaging;

/// <summary>
/// Long-running consumer that subscribes to one or more topics and
/// dispatches each deserialized message to a registered handler.
/// Commits offsets only after the handler succeeds, so a crash
/// mid-processing simply replays the message.
/// </summary>
public sealed class KafkaMessageConsumer<T> : IDisposable where T : class
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly IConsumer<string, string> _consumer;
    private readonly ILogger<KafkaMessageConsumer<T>> _logger;
    private readonly IMessageHandler<T> _handler;
    private readonly KafkaOptions _options;
    private readonly CancellationTokenSource _cts = new();
    private Task? _loopTask;

    public KafkaMessageConsumer(
        IOptions<KafkaOptions> options,
        IMessageHandler<T> handler,
        ILogger<KafkaMessageConsumer<T>> logger)
    {
        _options = options.Value;
        _logger = logger;
        _handler = handler;

        var consumerConfig = new ConsumerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            GroupId = _options.ConsumerGroupId,
            EnableAutoCommit = _options.EnableAutoCommit,
            AutoCommitIntervalMs = _options.CommitIntervalMs,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            SessionTimeoutMs = 30_000,
            MaxPollIntervalMs = 300_000,
            EnablePartitionEof = false,
            SecurityProtocol = ParseSecurityProtocol(_options.SecurityProtocol)
        };

        if (!string.IsNullOrWhiteSpace(_options.SaslMechanism))
        {
            consumerConfig.SaslMechanism = ParseSaslMechanism(_options.SaslMechanism!);
            consumerConfig.SaslUsername = _options.SaslUsername;
            consumerConfig.SaslPassword = _options.SaslPassword;
        }

        _consumer = new ConsumerBuilder<string, string>(consumerConfig)
            .SetErrorHandler((_, e) => _logger.LogError(
                "Kafka consumer error: {Code} - {Reason}", e.Code, e.Reason))
            .SetPartitionsAssignedHandler((_, parts) =>
                _logger.LogInformation("Assigned partitions: {Partitions}",
                    string.Join(",", parts.Select(p => p.Partition.Value))))
            .Build();
    }

    public void Start(IEnumerable<string> topics)
    {
        _consumer.Subscribe(topics);
        _loopTask = Task.Run(() => RunAsync(_cts.Token));
        _logger.LogInformation("Consumer started for topics: {Topics}", string.Join(",", topics));
    }

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            ConsumeResult<string, string>? result = null;
            try
            {
                result = _consumer.Consume(TimeSpan.FromMilliseconds(500));
                if (result is null || result.IsPartitionEOF)
                    continue;

                var headers = ExtractHeaders(result.Message.Headers);
                var message = JsonSerializer.Deserialize<T>(result.Message.Value, JsonOptions)
                    ?? throw new InvalidOperationException("Could not deserialize Kafka payload.");

                var envelope = new MessageEnvelope(
                    CorrelationId: headers.GetValueOrDefault("x-correlation-id"),
                    TenantId: headers.GetValueOrDefault("x-tenant-id"),
                    Headers: headers);

                var outcome = await _handler.HandleAsync(message, envelope, ct);
                if (outcome == MessageHandlerOutcome.Success)
                {
                    _consumer.Commit(result);
                }
                else
                {
                    _logger.LogWarning(
                        "Handler reported failure for {TopicPartitionOffset}; offset not committed.",
                        result.TopicPartitionOffset);
                }
            }
            catch (ConsumeException ex)
            {
                _logger.LogError(ex, "Consume failure: {Reason}", ex.Error.Reason);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unhandled error while processing {TopicPartitionOffset}",
                    result?.TopicPartitionOffset);
            }
        }

        _consumer.Close();
    }

    private static Dictionary<string, string> ExtractHeaders(Headers headers)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (headers is null) return dict;
        foreach (var h in headers)
            dict[h.Key] = Encoding.UTF8.GetString(h.GetValueBytes());
        return dict;
    }

    public async Task StopAsync()
    {
        _cts.Cancel();
        if (_loopTask is not null)
        {
            try
            {
                await _loopTask;
            }
            catch (OperationCanceledException)
            {
                // expected
            }
        }
    }

    public void Dispose()
    {
        try
        {
            _cts.Cancel();
            _consumer.Dispose();
        }
        catch
        {
            // ignored
        }
        _cts.Dispose();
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
}

public enum MessageHandlerOutcome
{
    Success,
    Failure
}

public interface IMessageHandler<T> where T : class
{
    Task<MessageHandlerOutcome> HandleAsync(T message, MessageEnvelope envelope, CancellationToken ct);
}
