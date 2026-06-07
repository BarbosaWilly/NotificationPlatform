using Notification.Domain.Enums;

namespace Notification.Domain.Entities;

/// <summary>
/// Aggregate root for a single outbound notification request.
/// Owns its attachments and tracks lifecycle transitions explicitly so
/// that no layer above has to interpret raw enums or guess at intent.
/// </summary>
public sealed class Notification
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string CorrelationId { get; private set; } = Guid.NewGuid().ToString("N");
    public NotificationChannel Channel { get; private set; }
    public string Destination { get; private set; } = string.Empty;
    public string Content { get; private set; } = string.Empty;
    public NotificationStatus Status { get; private set; } = NotificationStatus.Pending;
    public int RetryCount { get; private set; }
    public string? LastError { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? QueuedAt { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }
    public string? TenantId { get; private set; }

    private readonly List<Attachment> _attachments = new();
    public IReadOnlyCollection<Attachment> Attachments => _attachments.AsReadOnly();

    // EF / serializers
    private Notification() { }

    public Notification(
        NotificationChannel channel,
        string destination,
        string content,
        string? tenantId = null,
        IEnumerable<Attachment>? attachments = null,
        string? correlationId = null)
    {
        if (channel == NotificationChannel.Unknown)
            throw new ArgumentException("Channel must be specified.", nameof(channel));
        if (string.IsNullOrWhiteSpace(destination))
            throw new ArgumentException("Destination is required.", nameof(destination));
        if (content is null)
            throw new ArgumentNullException(nameof(content));

        Channel = channel;
        Destination = destination.Trim();
        Content = content;
        TenantId = tenantId;
        if (!string.IsNullOrWhiteSpace(correlationId))
            CorrelationId = correlationId!;

        if (attachments is not null)
            _attachments.AddRange(attachments);
    }

    public void AddAttachment(Attachment attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        _attachments.Add(attachment);
    }

    public void MarkQueued()
    {
        EnsureTransition(NotificationStatus.Pending, NotificationStatus.Failed);
        Status = NotificationStatus.Queued;
        QueuedAt = DateTimeOffset.UtcNow;
    }

    public void MarkProcessing()
    {
        EnsureTransition(NotificationStatus.Queued, NotificationStatus.Pending);
        Status = NotificationStatus.Processing;
    }

    public void MarkSent()
    {
        Status = NotificationStatus.Sent;
        SentAt = DateTimeOffset.UtcNow;
    }

    public void MarkDelivered()
    {
        Status = NotificationStatus.Delivered;
        DeliveredAt = DateTimeOffset.UtcNow;
    }

    public void MarkFailed(string error, bool deadLetter = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        LastError = error;
        RetryCount += 1;
        Status = deadLetter ? NotificationStatus.DeadLettered : NotificationStatus.Failed;
    }

    public void ResetForRetry()
    {
        Status = NotificationStatus.Pending;
        LastError = null;
    }

    private void EnsureTransition(params NotificationStatus[] allowed)
    {
        if (Array.IndexOf(allowed, Status) < 0)
            throw new InvalidOperationException(
                $"Illegal status transition from {Status}; expected one of [{string.Join(",", allowed)}].");
    }
}
