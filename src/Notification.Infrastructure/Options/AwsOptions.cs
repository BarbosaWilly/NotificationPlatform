namespace Notification.Infrastructure.Options;

public sealed class AwsOptions
{
    public const string SectionName = "AWS";

    public string Region { get; set; } = "us-east-1";
    public string? ServiceUrl { get; set; }
    public string S3Bucket { get; set; } = "notification-attachments";
    public string? S3KeyPrefix { get; set; } = "attachments";
    public string? SecretsManagerPrefix { get; set; }
    public bool UseCredentialsChain { get; set; } = true;
}
