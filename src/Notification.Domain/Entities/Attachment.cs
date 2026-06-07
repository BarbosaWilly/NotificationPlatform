namespace Notification.Domain.Entities;

/// <summary>
/// Describes a file that should ride along with a notification.
/// Files are referenced by S3 URI rather than embedded as raw bytes so the
/// message contract stays small and platform-agnostic.
/// </summary>
public sealed class Attachment
{
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public string S3Uri { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public string? Caption { get; private set; }

    // EF / serializers
    private Attachment() { }

    public Attachment(string fileName, string contentType, string s3Uri, long sizeBytes, string? caption = null)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("File name is required.", nameof(fileName));
        if (string.IsNullOrWhiteSpace(contentType))
            throw new ArgumentException("Content type is required.", nameof(contentType));
        if (string.IsNullOrWhiteSpace(s3Uri))
            throw new ArgumentException("S3 URI is required.", nameof(s3Uri));
        if (sizeBytes < 0)
            throw new ArgumentException("Size must be non-negative.", nameof(sizeBytes));

        FileName = fileName;
        ContentType = contentType;
        S3Uri = s3Uri;
        SizeBytes = sizeBytes;
        Caption = caption;
    }
}
