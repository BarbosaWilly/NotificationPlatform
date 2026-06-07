using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Notification.Application.Messaging;
using Notification.Application.Notifications.Commands.EnqueueNotification;
using Notification.Domain.Abstractions;
using Notification.Domain.Entities;
using Notification.Domain.Enums;
using Xunit;

namespace Notification.UnitTests.Application;

public class EnqueueNotificationHandlerTests
{
    [Fact]
    public async Task Handle_PersistsAndPublishes_AndReturnsTrackingId()
    {
        var repo = new Mock<INotificationRepository>();
        var publisher = new Mock<IMessagePublisher>();
        var domainEvents = new Mock<IPublisher>();

        var sut = new EnqueueNotificationHandler(
            repo.Object,
            publisher.Object,
            domainEvents.Object,
            NullLogger<EnqueueNotificationHandler>.Instance,
            TimeProvider.System);

        var cmd = new EnqueueNotificationCommand(
            Channel: NotificationChannel.WhatsApp,
            Destination: "+15555550100",
            Content: "hello",
            Attachments: null,
            TenantId: "tenant-a",
            CorrelationId: "corr-1");

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.NotificationId.Should().NotBeEmpty();
        result.Value.CorrelationId.Should().Be("corr-1");
        result.Value.Message.Attempt.Should().Be(1);
        result.Value.Message.TenantId.Should().Be("tenant-a");

        repo.Verify(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()),
            Times.Once);
        publisher.Verify(p => p.PublishAsync(
                Topics.NotificationsDispatch,
                It.Is<NotificationMessage>(m => m.Destination == "+15555550100"),
                It.Is<MessageEnvelope>(e => e.CorrelationId == "corr-1" && e.TenantId == "tenant-a"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WhenPublishFails_ReturnsFailure_AndKeepsRow()
    {
        var repo = new Mock<INotificationRepository>();
        var publisher = new Mock<IMessagePublisher>();
        publisher.Setup(p => p.PublishAsync(
                It.IsAny<string>(),
                It.IsAny<NotificationMessage>(),
                It.IsAny<MessageEnvelope>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("kafka down"));

        var sut = new EnqueueNotificationHandler(
            repo.Object,
            publisher.Object,
            Mock.Of<IPublisher>(),
            NullLogger<EnqueueNotificationHandler>.Instance,
            TimeProvider.System);

        var result = await sut.Handle(
            new EnqueueNotificationCommand(NotificationChannel.Telegram, "123", "hi"),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("kafka down");

        // The DB row is still written so a sweeper can pick it up later.
        repo.Verify(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
