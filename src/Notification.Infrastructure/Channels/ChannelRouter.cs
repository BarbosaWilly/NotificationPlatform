using Microsoft.Extensions.Logging;
using Notification.Domain.Abstractions;
using Notification.Domain.Enums;

namespace Notification.Infrastructure.Channels;

/// <summary>
/// Resolves a channel adapter by enum. The router itself is cheap,
/// so we don't bother caching — adapters are registered as singletons
/// and lookups are O(1) over a dictionary built once at startup.
/// </summary>
public sealed class ChannelRouter
{
    private readonly Dictionary<NotificationChannel, IChannelAdapter> _adapters;
    private readonly ILogger<ChannelRouter> _logger;

    public ChannelRouter(
        IEnumerable<IChannelAdapter> adapters,
        ILogger<ChannelRouter> logger)
    {
        _adapters = adapters.ToDictionary(a => a.Channel);
        _logger = logger;
    }

    public IChannelAdapter Resolve(NotificationChannel channel)
    {
        if (_adapters.TryGetValue(channel, out var adapter))
            return adapter;
        _logger.LogError("No adapter registered for channel {Channel}", channel);
        throw new NotSupportedException(
            $"No channel adapter is registered for '{channel}'. " +
            "Register one in DependencyInjection.AddChannelAdapters().");
    }
}
