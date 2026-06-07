using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Notification.Domain.Abstractions;
using Notification.Domain.Enums;
using Notification.Infrastructure.Channels;
using Notification.Infrastructure.Channels.Telegram;
using Notification.Infrastructure.Channels.WhatsApp;
using Notification.Infrastructure.Messaging;
using Notification.Infrastructure.Options;
using Notification.Infrastructure.Persistence;
using Notification.Infrastructure.Resilience;
using Notification.Infrastructure.Storage;

namespace Notification.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Wires all Infrastructure services: AWS clients, Kafka
    /// publisher/adapters, channel adapters, file storage, etc.
    /// Call this from API and Worker startup.
    /// </summary>
    public static IServiceCollection AddNotificationInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<KafkaOptions>(configuration.GetSection(KafkaOptions.SectionName));
        services.Configure<AwsOptions>(configuration.GetSection(AwsOptions.SectionName));
        services.Configure<WhatsAppOptions>(configuration.GetSection(WhatsAppOptions.SectionName));
        services.Configure<TelegramOptions>(configuration.GetSection(TelegramOptions.SectionName));

        // AWS S3
        services.AddSingleton<IAmazonS3>(sp =>
        {
            var opts = configuration.GetSection(AwsOptions.SectionName).Get<AwsOptions>() ?? new AwsOptions();
            var clientConfig = new AmazonS3Config
            {
                RegionEndpoint = RegionEndpoint.GetBySystemName(opts.Region)
            };
            if (!string.IsNullOrWhiteSpace(opts.ServiceUrl))
                clientConfig.ServiceURL = opts.ServiceUrl;

            return opts.UseCredentialsChain
                ? new AmazonS3Client(FallbackCredentialsFactory.GetCredentials(), clientConfig)
                : new AmazonS3Client(clientConfig);
        });

        services.AddSingleton<IFileStorage, S3FileStorage>();

        // Kafka publisher (singleton — producer pool)
        services.AddSingleton<IMessagePublisher, KafkaMessagePublisher>();
        services.AddSingleton<DeadLetterPublisher>();

        // Channel adapters
        services.AddChannelAdapters(configuration);

        // Channel router
        services.AddSingleton<ChannelRouter>();

        // Persistence: in-memory by default. Swap for EF Core / Dapper
        // in production by replacing this registration.
        services.AddSingleton<INotificationRepository, InMemoryNotificationRepository>();

        return services;
    }

    public static IServiceCollection AddChannelAdapters(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // WhatsApp — uses a typed HttpClient with the standard
        // channel-provider resilience pipeline.
        services.AddHttpClient<WhatsAppChannelAdapter>((sp, http) =>
        {
            var opts = configuration
                .GetSection(WhatsAppOptions.SectionName)
                .Get<WhatsAppOptions>() ?? new WhatsAppOptions();
            if (!string.IsNullOrWhiteSpace(opts.BaseUrl))
                http.BaseAddress = new Uri(opts.BaseUrl.TrimEnd('/') + "/");
            http.Timeout = opts.Timeout + TimeSpan.FromSeconds(5);
        })
        .AddResilienceHandler(HttpResiliencePolicies.ChannelProvider,
            builder => builder.AddChannelProviderDefaults());

        // Telegram — singleton adapter that owns its own bot client.
        services.AddSingleton<TelegramChannelAdapter>();

        services.AddSingleton<IChannelAdapter>(sp => sp.GetRequiredService<WhatsAppChannelAdapter>());
        services.AddSingleton<IChannelAdapter>(sp => sp.GetRequiredService<TelegramChannelAdapter>());

        return services;
    }
}
