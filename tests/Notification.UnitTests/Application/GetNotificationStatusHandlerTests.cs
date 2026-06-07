using FluentAssertions;
using Moq;
using Notification.Application.Notifications.Queries.GetNotificationStatus;
using Notification.Domain.Abstractions;
using Notification.Domain.Enums;
using Xunit;

namespace Notification.UnitTests.Application;

public class GetNotificationStatusHandlerTests
{
    [Fact]
    public async Task Handle_ReturnsFailure_WhenIdAndCorrelationIdAreBothMissing()
    {
        var repo = new Mock<INotificationRepository>();
        var sut = new GetNotificationStatusHandler(repo.Object);

        var result = await sut.Handle(new GetNotificationStatusQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("required");
    }

    [Fact]
    public async Task Handle_ReturnsDto_WhenFound()
    {
        var repo = new Mock<INotificationRepository>();
        var id = Guid.NewGuid();
        var entity = new Notification.Domain.Entities.Notification(
            NotificationChannel.WhatsApp, "+15555550100", "hello");
        // Use reflection to set Id for testability without exposing a setter
        typeof(Notification.Domain.Entities.Notification)
            .GetProperty(nameof(Notification.Domain.Entities.Notification.Id))!
            .SetValue(entity, id);

        repo.Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var sut = new GetNotificationStatusHandler(repo.Object);
        var result = await sut.Handle(
            new GetNotificationStatusQuery(NotificationId: id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.NotificationId.Should().Be(id);
        result.Value.Channel.Should().Be(NotificationChannel.WhatsApp);
    }
}
