using Notification.Domain.Enums;

namespace Notification.Domain.Abstractions;

/// <summary>
/// Contract every channel adapter (WhatsApp, Telegram, future SMS/Email/Push)
/// must implement. Workers route a message to the adapter that matches
/// the requested channel; orchestration stays in the Application layer.
/// </summary>
public interface IChannelAdapter
{
    NotificationChannel Channel { get; }
    Task<ChannelDeliveryResult> SendAsync(ChannelDeliveryRequest request, CancellationToken ct = default);
}

public sealed record ChannelDeliveryRequest(
    Guid NotificationId,
    string CorrelationId,
    string Destination,
    string Content,
    IReadOnlyList<ChannelAttachment> Attachments);

public sealed record ChannelAttachment(
    string FileName,
    string ContentType,
    string S3Uri,
    long SizeBytes,
    string? Caption);

public sealed record ChannelDeliveryResult(
    bool Success,
    string? ProviderMessageId,
    string? Error,
    bool ShouldDeadLetter = false);
