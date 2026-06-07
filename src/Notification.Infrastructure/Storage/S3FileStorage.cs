using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Notification.Domain.Abstractions;
using Notification.Infrastructure.Options;

namespace Notification.Infrastructure.Storage;

/// <summary>
/// Stores attachments in S3 and returns an s3:// URI that downstream
/// channel adapters can hand to their provider. Pre-signed URLs are
/// generated on demand for providers that require a public link.
/// </summary>
public sealed class S3FileStorage : IFileStorage
{
    private readonly IAmazonS3 _s3;
    private readonly AwsOptions _options;
    private readonly ILogger<S3FileStorage> _logger;

    public S3FileStorage(
        IAmazonS3 s3,
        IOptions<AwsOptions> options,
        ILogger<S3FileStorage> logger)
    {
        _s3 = s3;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<StoredFile> UploadAsync(
        Stream content,
        StoredFileMetadata metadata,
        CancellationToken ct = default)
    {
        var key = BuildKey(metadata);
        var request = new PutObjectRequest
        {
            BucketName = _options.S3Bucket,
            Key = key,
            InputStream = content,
            ContentType = metadata.ContentType,
            ServerSideEncryptionMethod = ServerSideEncryptionMethod.AES256
        };
        request.Metadata.Add("original-name", metadata.FileName);

        var response = await _s3.PutObjectAsync(request, ct);
        _logger.LogInformation(
            "Uploaded {Bytes} bytes to s3://{Bucket}/{Key} (etag {Etag})",
            content.Length, _options.S3Bucket, key, response.ETag);

        return new StoredFile(
            Uri: $"s3://{_options.S3Bucket}/{key}",
            SizeBytes: content.Length,
            ContentType: metadata.ContentType);
    }

    public async Task<Stream> OpenReadAsync(string uri, CancellationToken ct = default)
    {
        var (bucket, key) = ParseS3Uri(uri);
        var response = await _s3.GetObjectAsync(bucket, key, ct);
        return response.ResponseStream;
    }

    public async Task DeleteAsync(string uri, CancellationToken ct = default)
    {
        var (bucket, key) = ParseS3Uri(uri);
        await _s3.DeleteObjectAsync(bucket, key, ct);
    }

    public async Task<string> GeneratePresignedUrlAsync(
        string uri, TimeSpan lifetime, CancellationToken ct = default)
    {
        var (bucket, key) = ParseS3Uri(uri);
        var request = new GetPreSignedUrlRequest
        {
            BucketName = bucket,
            Key = key,
            Expires = DateTime.UtcNow.Add(lifetime),
            Protocol = Protocol.HTTPS,
            Verb = HttpVerb.GET
        };
        return await Task.FromResult(_s3.GetPreSignedURL(request));
    }

    private string BuildKey(StoredFileMetadata metadata)
    {
        var prefix = _options.S3KeyPrefix;
        var folder = string.IsNullOrWhiteSpace(metadata.Folder) ? "general" : metadata.Folder;
        var safeName = Guid.NewGuid().ToString("N");
        var ext = Path.GetExtension(metadata.FileName);
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(prefix)) parts.Add(prefix.Trim('/'));
        parts.Add(folder.Trim('/'));
        parts.Add($"{safeName}{ext}");
        return string.Join('/', parts);
    }

    private static (string Bucket, string Key) ParseS3Uri(string uri)
    {
        if (!uri.StartsWith("s3://", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Not a valid s3 URI: {uri}", nameof(uri));
        var trimmed = uri.Substring(5);
        var slash = trimmed.IndexOf('/');
        if (slash < 1)
            throw new ArgumentException($"Cannot parse bucket/key from: {uri}", nameof(uri));
        return (trimmed.Substring(0, slash), trimmed.Substring(slash + 1));
    }
}
