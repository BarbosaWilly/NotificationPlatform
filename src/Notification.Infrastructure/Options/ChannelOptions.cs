namespace Notification.Infrastructure.Options;

public sealed class WhatsAppOptions
{
    public const string SectionName = "Channels:WhatsApp";

    public string BaseUrl { get; set; } = "https://graph.facebook.com/v20.0";
    public string PhoneNumberId { get; set; } = string.Empty;
    public string AccessToken { get; set; } = string.Empty;
    public string? SecretName { get; set; }
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(15);
    public int MaxRetries { get; set; } = 3;
}

public sealed class TelegramOptions
{
    public const string SectionName = "Channels:Telegram";

    public string BotToken { get; set; } = string.Empty;
    public string? SecretName { get; set; }
    public string? ApiBaseUrl { get; set; }
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(15);
    public int MaxRetries { get; set; } = 3;
}
