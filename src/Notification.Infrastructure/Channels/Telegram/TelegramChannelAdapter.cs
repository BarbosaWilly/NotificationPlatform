using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Notification.Domain.Abstractions;
using Notification.Domain.Enums;
using Notification.Infrastructure.Options;
using Notification.Infrastructure.Storage;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Notification.Infrastructure.Channels.Telegram;

/// <summary>
/// Sends notifications through the Telegram Bot API. We use the
/// official Telegram.Bot client for protocol correctness and to
/// inherit its retry-aware file uploads for large documents.
/// </summary>
public sealed class TelegramChannelAdapter : IChannelAdapter
{
    public NotificationChannel Channel => NotificationChannel.Telegram;

    private readonly ITelegramBotClient _client;
    private readonly TelegramOptions _options;
    private readonly IFileStorage _fileStorage;
    private readonly ILogger<TelegramChannelAdapter> _logger;

    public TelegramChannelAdapter(
        IOptions<TelegramOptions> options,
        IFileStorage fileStorage,
        ILogger<TelegramChannelAdapter> logger)
    {
        _options = options.Value;
        _fileStorage = fileStorage;
        _logger = logger;

        if (string.IsNullOrWhiteSpace(_options.BotToken))
            throw new InvalidOperationException("Telegram bot token is not configured.");

        _client = string.IsNullOrWhiteSpace(_options.ApiBaseUrl)
            ? new TelegramBotClient(_options.BotToken)
            : new TelegramBotClient(_options.BotToken, new HttpClient
            {
                BaseAddress = new Uri(_options.ApiBaseUrl!),
                Timeout = _options.Timeout + TimeSpan.FromSeconds(5)
            });
    }

    public async Task<ChannelDeliveryResult> SendAsync(
        ChannelDeliveryRequest request, CancellationToken ct = default)
    {
        try
        {
            if (!long.TryParse(request.Destination, out var chatId))
                return Fail("Telegram chat id must be a numeric value.", deadLetter: true);

            if (request.Attachments.Count == 0)
                return await SendTextAsync(chatId, request, ct);

            return await SendWithAttachmentAsync(chatId, request, ct);
        }
        catch (ApiRequestException ex) when (ex.ErrorCode is 429)
        {
            _logger.LogWarning(ex, "Telegram throttled the bot; will retry.");
            return Fail("Telegram throttled: " + ex.Message, deadLetter: false);
        }
        catch (ApiRequestException ex) when (ex.Parameters?.RetryAfter is { } retry)
        {
            _logger.LogWarning(ex, "Telegram asked for {Seconds}s retry.", retry);
            return Fail($"Telegram retry-after {retry:F0}s", deadLetter: false);
        }
        catch (ApiRequestException ex)
        {
            _logger.LogError(ex, "Telegram API error: {Code}", ex.ErrorCode);
            return Fail($"Telegram API error: {ex.Message}", deadLetter: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while calling Telegram.");
            return Fail("Unexpected error: " + ex.Message, deadLetter: false);
        }
    }

    private async Task<ChannelDeliveryResult> SendTextAsync(
        long chatId, ChannelDeliveryRequest request, CancellationToken ct)
    {
        var msg = await _client.SendTextMessageAsync(
            chatId: chatId,
            text: request.Content,
            parseMode: ParseMode.Markdown,
            cancellationToken: ct);

        return new ChannelDeliveryResult(true, msg.MessageId.ToString(), null);
    }

    private async Task<ChannelDeliveryResult> SendWithAttachmentAsync(
        long chatId, ChannelDeliveryRequest request, CancellationToken ct)
    {
        var attachment = request.Attachments[0];
        await using var stream = await _fileStorage.OpenReadAsync(attachment.S3Uri, ct);
        var input = InputFile.FromStream(stream, attachment.FileName);

        var msg = await _client.SendDocumentAsync(
            chatId: chatId,
            document: input,
            caption: attachment.Caption ?? request.Content,
            parseMode: ParseMode.Markdown,
            cancellationToken: ct);

        return new ChannelDeliveryResult(true, msg.MessageId.ToString(), null);
    }

    private static ChannelDeliveryResult Fail(string error, bool deadLetter) =>
        new(false, null, error, deadLetter);
}
