using FluentAssertions;
using Notification.Application.Messaging;
using Notification.Application.Notifications.Commands.EnqueueNotification;
using Notification.Domain.Enums;
using Xunit;

namespace Notification.UnitTests.Application;

public class EnqueueNotificationValidatorTests
{
    private readonly EnqueueNotificationValidator _sut = new();

    [Fact]
    public void Valid_Command_Passes()
    {
        var cmd = new EnqueueNotificationCommand(
            NotificationChannel.WhatsApp, "+15555550100", "hello");

        var result = _sut.Validate(cmd);
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(NotificationChannel.Unknown)]
    [InlineData(NotificationChannel.WhatsApp)]
    public void Channel_MustBeSpecified(NotificationChannel channel)
    {
        var cmd = new EnqueueNotificationCommand(channel, "+1", "hi");
        _sut.Validate(cmd).IsValid.Should().Be(channel != NotificationChannel.Unknown);
    }

    [Fact]
    public void Empty_Destination_Fails()
    {
        var cmd = new EnqueueNotificationCommand(NotificationChannel.Telegram, "", "hi");
        _sut.Validate(cmd).IsValid.Should().BeFalse();
    }

    [Fact]
    public void TooManyAttachments_Fails()
    {
        var attachments = Enumerable.Range(0, 11)
            .Select(i => new AttachmentPayload($"a{i}.pdf", "application/pdf", $"s3://x/{i}", 1, null))
            .ToList();
        var cmd = new EnqueueNotificationCommand(
            NotificationChannel.WhatsApp, "+1", "hi", attachments);

        _sut.Validate(cmd).IsValid.Should().BeFalse();
    }
}
