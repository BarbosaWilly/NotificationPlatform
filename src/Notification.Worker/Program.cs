using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Notification.Application;
using Notification.Application.Messaging;
using Notification.Infrastructure;
using Notification.Infrastructure.Messaging;
using Notification.Worker.Consumers;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Settings.Configuration;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSerilog((sp, cfg) => cfg
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithEnvironmentName()
    .Enrich.WithProperty("service.name", "notification-worker")
    .WriteTo.Console());

builder.Services.AddNotificationApplication();
builder.Services.AddNotificationInfrastructure(builder.Configuration);

// The Kafka consumer needs a scoped handler that uses scoped services
// (MediatR, repository). We register a per-message scope resolver.
builder.Services.AddSingleton<DispatchHandler>();
builder.Services.AddSingleton<IMessageHandler<NotificationMessage>>(sp => sp.GetRequiredService<DispatchHandler>());

builder.Services.AddSingleton<KafkaMessageConsumer<NotificationMessage>>(sp =>
{
    var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Notification.Infrastructure.Options.KafkaOptions>>();
    var handler = sp.GetRequiredService<IMessageHandler<NotificationMessage>>();
    var logger = sp.GetRequiredService<ILogger<KafkaMessageConsumer<NotificationMessage>>>();
    return new KafkaMessageConsumer<NotificationMessage>(opts, handler, logger);
});

builder.Services.AddHostedService<NotificationConsumerHostedService>();

builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService(
        serviceName: "notification-worker",
        serviceVersion: typeof(Program).Assembly.GetName().Version?.ToString() ?? "1.0.0"))
    .WithTracing(t => t
        .AddSource("NotificationPlatform")
        .AddHttpClientInstrumentation())
    .WithMetrics(m => m.AddRuntimeInstrumentation());

builder.Services.AddHealthChecks()
    .AddCheck("self", () => Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy(), tags: new[] { "live" });

var host = builder.Build();
host.Run();
