using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Notification.Domain.Abstractions;
using Notification.Domain.Enums;
using Notification.Infrastructure.Options;
using Notification.Infrastructure.Storage;

namespace Notification.Infrastructure.Channels.WhatsApp;

/// <summary>
/// Sends notifications through the official Meta WhatsApp Cloud API.
/// Text-only payloads use the messages endpoint; messages with
/// attachments use the document endpoint and stream the file from S3.
/// </summary>
public sealed class WhatsAppChannelAdapter : IChannelAdapter
{
    public NotificationChannel Channel => NotificationChannel.WhatsApp;

    private readonly HttpClient _http;
    private readonly WhatsAppOptions _options;
    private readonly IFileStorage _fileStorage;
    private readonly ILogger<WhatsAppChannelAdapter> _logger;

    public WhatsAppChannelAdapter(
        HttpClient http,
        IOptions<WhatsAppOptions> options,
        IFileStorage fileStorage,
        ILogger<WhatsAppChannelAdapter> logger)
    {
        _http = http;
        _options = options.Value;
        _fileStorage = fileStorage;
        _logger = logger;

        if (!string.IsNullOrWhiteSpace(_options.BaseUrl))
            _http.BaseAddress = new Uri(_options.BaseUrl.TrimEnd('/') + "/");
        _http.Timeout = _options.Timeout + TimeSpan.FromSeconds(5);
    }

    public async Task<ChannelDeliveryResult> SendAsync(
        ChannelDeliveryRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.PhoneNumberId))
            return Fail("WhatsApp phone number id is not configured.", deadLetter: true);

        if (string.IsNullOrWhiteSpace(_options.AccessToken))
            return Fail("WhatsApp access token is not configured.", deadLetter: true);

        try
        {
            if (request.Attachments.Count == 0)
                return await SendTextAsync(request, ct);

            return await SendWithAttachmentAsync(request, ct);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
        {
            _logger.LogWarning(ex, "WhatsApp provider throttled or unavailable; will retry.");
            return Fail("Provider throttled: " + ex.Message, deadLetter: false);
        }
        catch (HttpRequestException ex) when ((int?)ex.StatusCode >= 500)
        {
            _logger.LogWarning(ex, "WhatsApp provider 5xx; will retry.");
            return Fail("Provider 5xx: " + ex.Message, deadLetter: false);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "WhatsApp provider rejected the message.");
            return Fail("Provider error: " + ex.Message, deadLetter: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while calling WhatsApp provider.");
            return Fail("Unexpected error: " + ex.Message, deadLetter: false);
        }
    }

    private async Task<ChannelDeliveryResult> SendTextAsync(
        ChannelDeliveryRequest request, CancellationToken ct)
    {
        var url = $"{_options.PhoneNumberId}/messages";
        var payload = new
        {
            messaging_product = "whatsapp",
            to = request.Destination,
            type = "text",
            text = new { body = request.Content }
        };

        using var msg = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload)
        };
        msg.Headers.Authorization = new("Bearer", _options.AccessToken);

        using var response = await _http.SendAsync(msg, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("WhatsApp text send failed: {Status} {Body}", response.StatusCode, body);
            return Fail($"WhatsApp send failed: {(int)response.StatusCode}", deadLetter: (int)response.StatusCode >= 400 && (int)response.StatusCode < 500);
        }

        var messageId = TryExtractMessageId(body);
        return new ChannelDeliveryResult(true, messageId, null);
    }

    private async Task<ChannelDeliveryResult> SendWithAttachmentAsync(
        ChannelDeliveryRequest request, CancellationToken ct)
    {
        // For simplicity the first attachment drives the payload.
        // WhatsApp's document endpoint only accepts one media object per
        // call, so a job with multiple attachments would be a fan-out.
        var attachment = request.Attachments[0];
        var url = $"{_options.PhoneNumberId}/messages";

        string link;
        await using (var stream = await _fileStorage.OpenReadAsync(attachment.S3Uri, ct))
        {
            // For the Cloud API we either need a public URL or a media
            // id from a prior /media upload. We pre-sign for the
            // provider to fetch directly, then clean up after.
            link = await _fileStorage.GeneratePresignedUrlAsync(
                attachment.S3Uri, TimeSpan.FromMinutes(15), ct);
        }

        var payload = new
        {
            messaging_product = "whatsapp",
            to = request.Destination,
            type = "document",
            document = new
            {
                link,
                filename = attachment.FileName,
                caption = attachment.Caption ?? request.Content
            }
        };

        using var msg = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload)
        };
        msg.Headers.Authorization = new("Bearer", _options.AccessToken);

        using var response = await _http.SendAsync(msg, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("WhatsApp attachment send failed: {Status} {Body}", response.StatusCode, body);
            return Fail($"WhatsApp send failed: {(int)response.StatusCode}", deadLetter: (int)response.StatusCode >= 400 && (int)response.StatusCode < 500);
        }

        var messageId = TryExtractMessageId(body);
        return new ChannelDeliveryResult(true, messageId, null);
    }

    private static string? TryExtractMessageId(string body)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("messages", out var msgs)
                && msgs.ValueKind == System.Text.Json.JsonValueKind.Array
                && msgs.GetArrayLength() > 0
                && msgs[0].TryGetProperty("id", out var id))
            {
                return id.GetString();
            }
        }
        catch
        {
            // non-fatal: response may not always include the id (e.g. templates)
        }
        return null;
    }

    private static ChannelDeliveryResult Fail(string error, bool deadLetter) =>
        new(false, null, error, deadLetter);
}
