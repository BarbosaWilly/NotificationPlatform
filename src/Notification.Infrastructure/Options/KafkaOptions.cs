namespace Notification.Infrastructure.Options;

public sealed class KafkaOptions
{
    public const string SectionName = "Kafka";

    public string BootstrapServers { get; set; } = "localhost:9092";
    public string ConsumerGroupId { get; set; } = "notification-worker";
    public int RequestTimeoutMs { get; set; } = 30_000;
    public int MessageTimeoutMs { get; set; } = 30_000;
    public int MaxRetries { get; set; } = 5;
    public int RetryBackoffMs { get; set; } = 500;
    public int CommitIntervalMs { get; set; } = 5_000;
    public bool EnableAutoCommit { get; set; } = false;
    public string SecurityProtocol { get; set; } = "Plaintext";
    public string? SaslMechanism { get; set; }
    public string? SaslUsername { get; set; }
    public string? SaslPassword { get; set; }
}
