using Notification.Domain.Enums;

namespace Notification.Application.Messaging;

/// <summary>
/// Wire-format contract for messages on the notification topic.
/// Kept as a plain record so producer and consumer never drift from
/// the JSON schema used on the bus.
/// </summary>
public sealed record NotificationMessage(
    Guid NotificationId,
    string CorrelationId,
    NotificationChannel Channel,
    string Destination,
    string Content,
    IReadOnlyList<AttachmentPayload> Attachments,
    DateTimeOffset EnqueuedAt,
    int Attempt,
    string? TenantId)
{
    public const string SchemaVersion = "1.0";
    public string Schema => SchemaVersion;
}

public sealed record AttachmentPayload(
    string FileName,
    string ContentType,
    string S3Uri,
    long SizeBytes,
    string? Caption);
