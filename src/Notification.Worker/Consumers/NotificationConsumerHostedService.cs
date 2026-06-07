using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Notification.Application.Messaging;
using Notification.Infrastructure.Messaging;

namespace Notification.Worker.Consumers;

/// <summary>
/// Background service that owns the Kafka consumer lifecycle. Each
/// consumed NotificationMessage is routed to the matching channel
/// adapter by the registered <see cref="DispatchHandler"/>.
/// </summary>
public sealed class NotificationConsumerHostedService : BackgroundService
{
    private readonly KafkaMessageConsumer<NotificationMessage> _consumer;
    private readonly ILogger<NotificationConsumerHostedService> _logger;

    public NotificationConsumerHostedService(
        KafkaMessageConsumer<NotificationMessage> consumer,
        ILogger<NotificationConsumerHostedService> logger)
    {
        _consumer = consumer;
        _logger = logger;
    }

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        _consumer.Start(new[] { Topics.NotificationsDispatch });
        _logger.LogInformation("Kafka consumer started for topic {Topic}", Topics.NotificationsDispatch);
        return base.StartAsync(cancellationToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Kafka consumer is stopping.");
        await _consumer.StopAsync();
        await base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The Kafka consumer manages its own loop in a background task.
        // We just need to keep the hosted service alive until shutdown.
        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // expected on shutdown
        }
    }
}
