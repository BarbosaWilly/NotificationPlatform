using FluentAssertions;
using Notification.Domain.Entities;
using Notification.Domain.Enums;
using Notification.Infrastructure.Persistence;
using Xunit;

namespace Notification.IntegrationTests.Infrastructure;

/// <summary>
/// Smoke test for the default in-memory repository. The same
/// assertions would hold for an EF Core or Dapper implementation
/// once the schema is mapped.
/// </summary>
public class InMemoryRepositoryTests
{
    [Fact]
    public async Task Add_ThenGetById_Roundtrips()
    {
        var repo = new InMemoryNotificationRepository();
        var entity = new Notification.Domain.Entities.Notification(
            NotificationChannel.Telegram, "123", "hello");

        await repo.AddAsync(entity);
        var loaded = await repo.GetByIdAsync(entity.Id);

        loaded.Should().NotBeNull();
        loaded!.Destination.Should().Be("123");
    }

    [Fact]
    public async Task GetByCorrelationId_ReturnsCorrectEntity()
    {
        var repo = new InMemoryNotificationRepository();
        var a = new Notification.Domain.Entities.Notification(
            NotificationChannel.WhatsApp, "+1", "a", correlationId: "corr-a");
        var b = new Notification.Domain.Entities.Notification(
            NotificationChannel.WhatsApp, "+2", "b", correlationId: "corr-b");

        await repo.AddAsync(a);
        await repo.AddAsync(b);

        var loaded = await repo.GetByCorrelationIdAsync("corr-b");
        loaded.Should().NotBeNull();
        loaded!.Destination.Should().Be("+2");
    }
}
