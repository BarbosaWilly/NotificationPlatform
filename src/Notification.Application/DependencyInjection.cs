using System.Reflection;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Notification.Application.Common.Behaviors;

namespace Notification.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Wires the Application layer into the host's DI container. Call this
    /// from both API and Worker startup so the same handlers are available
    /// in both processes.
    /// </summary>
    public static IServiceCollection AddNotificationApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
        });

        services.AddValidatorsFromAssembly(assembly);

        // MediatR pipeline: validation -> logging.
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));

        services.AddSingleton(TimeProvider.System);

        return services;
    }
}
