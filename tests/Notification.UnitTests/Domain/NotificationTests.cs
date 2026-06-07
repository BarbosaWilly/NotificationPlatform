using FluentAssertions;
using Notification.Domain.Entities;
using Notification.Domain.Enums;
using Xunit;

namespace Notification.UnitTests.Domain;

public class NotificationTests
{
    [Fact]
    public void Constructor_RequiresChannel()
    {
        var act = () => new Notification.Domain.Entities.Notification(
            channel: NotificationChannel.Unknown,
            destination: "+15555550100",
            content: "hello");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Constructor_RequiresDestination()
    {
        var act = () => new Notification.Domain.Entities.Notification(
            channel: NotificationChannel.WhatsApp,
            destination: "",
            content: "hello");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void MarkQueued_SetsStatus()
    {
        var n = NewNotification();
        n.MarkQueued();

        n.Status.Should().Be(NotificationStatus.Queued);
        n.QueuedAt.Should().NotBeNull();
    }

    [Fact]
    public void MarkSent_AfterQueueing_Works()
    {
        var n = NewNotification();
        n.MarkQueued();
        n.MarkSent();

        n.Status.Should().Be(NotificationStatus.Sent);
        n.SentAt.Should().NotBeNull();
    }

    [Fact]
    public void MarkQueued_FromProcessing_Throws()
    {
        var n = NewNotification();
        n.MarkQueued();
        n.MarkProcessing();

        // Processing -> Queued is not a valid transition; we expect an
        // InvalidOperationException to prevent accidental re-queues.
        var act = () => n.MarkQueued();
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MarkFailed_IncrementsRetryCount()
    {
        var n = NewNotification();
        n.MarkQueued();
        n.MarkFailed("first");
        n.MarkFailed("second");

        n.RetryCount.Should().Be(2);
        n.LastError.Should().Be("second");
    }

    [Fact]
    public void MarkFailed_WithDeadLetterFlag_UpdatesStatus()
    {
        var n = NewNotification();
        n.MarkQueued();
        n.MarkFailed("permanent", deadLetter: true);

        n.Status.Should().Be(NotificationStatus.DeadLettered);
    }

    [Fact]
    public void AddAttachment_AppendsToCollection()
    {
        var n = NewNotification();
        var attachment = new Attachment("a.pdf", "application/pdf", "s3://x/a.pdf", 100);

        n.AddAttachment(attachment);

        n.Attachments.Should().HaveCount(1);
    }

    private static Notification.Domain.Entities.Notification NewNotification() =>
        new(NotificationChannel.WhatsApp, "+15555550100", "hello");
}
