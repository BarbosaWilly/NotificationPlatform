namespace Notification.Domain.Abstractions;

/// <summary>
/// Storage abstraction for binary attachments. The default implementation
/// uploads to S3 (see Infrastructure), but tests can swap in a local
/// filesystem implementation without touching upstream code.
/// </summary>
public interface IFileStorage
{
    Task<StoredFile> UploadAsync(Stream content, StoredFileMetadata metadata, CancellationToken ct = default);
    Task<Stream> OpenReadAsync(string uri, CancellationToken ct = default);
    Task DeleteAsync(string uri, CancellationToken ct = default);
    Task<string> GeneratePresignedUrlAsync(string uri, TimeSpan lifetime, CancellationToken ct = default);
}

public sealed record StoredFileMetadata(
    string FileName,
    string ContentType,
    string? Folder = null);

public sealed record StoredFile(
    string Uri,
    long SizeBytes,
    string ContentType);
