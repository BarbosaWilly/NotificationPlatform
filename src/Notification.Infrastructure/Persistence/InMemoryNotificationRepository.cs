using System.Collections.Concurrent;
using Notification.Domain.Abstractions;
using NotificationEntity = Notification.Domain.Entities.Notification;

namespace Notification.Infrastructure.Persistence;

/// <summary>
/// Thread-safe in-memory implementation of <see cref="INotificationRepository"/>.
/// Suitable for unit tests, demos, and local runs where standing up a
/// database would be overkill. In production, replace with an EF Core
/// or Dapper-backed implementation that resolves the same interface.
/// </summary>
public sealed class InMemoryNotificationRepository : INotificationRepository
{
    private readonly ConcurrentDictionary<Guid, NotificationEntity> _store = new();

    public Task AddAsync(NotificationEntity notification, CancellationToken ct = default)
    {
        if (!_store.TryAdd(notification.Id, notification))
            throw new InvalidOperationException(
                $"Notification {notification.Id} already exists.");
        return Task.CompletedTask;
    }

    public Task<NotificationEntity?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        _store.TryGetValue(id, out var n);
        return Task.FromResult<NotificationEntity?>(n);
    }

    public Task<NotificationEntity?> GetByCorrelationIdAsync(
        string correlationId, CancellationToken ct = default)
    {
        var n = _store.Values
            .FirstOrDefault(x => string.Equals(
                x.CorrelationId, correlationId, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult<NotificationEntity?>(n);
    }

    public Task UpdateAsync(NotificationEntity notification, CancellationToken ct = default)
    {
        _store[notification.Id] = notification;
        return Task.CompletedTask;
    }
}
