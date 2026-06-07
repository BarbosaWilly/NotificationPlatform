using NotificationEntity = Notification.Domain.Entities.Notification;

namespace Notification.Domain.Abstractions;

/// <summary>
/// Persistence boundary for the Notification aggregate. Implemented in
/// Infrastructure so the Domain layer stays storage-agnostic.
/// </summary>
public interface INotificationRepository
{
    Task AddAsync(NotificationEntity notification, CancellationToken ct = default);
    Task<NotificationEntity?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<NotificationEntity?> GetByCorrelationIdAsync(string correlationId, CancellationToken ct = default);
    Task UpdateAsync(NotificationEntity notification, CancellationToken ct = default);
}
