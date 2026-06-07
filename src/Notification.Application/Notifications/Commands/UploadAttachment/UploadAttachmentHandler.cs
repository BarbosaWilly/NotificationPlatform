using MediatR;
using Notification.Application.Common;
using Notification.Application.Messaging;
using Notification.Domain.Abstractions;

namespace Notification.Application.Notifications.Commands.UploadAttachment;

public sealed class UploadAttachmentHandler
    : IRequestHandler<UploadAttachmentCommand, Result<AttachmentPayload>>
{
    private const int MaxAttachmentBytes = 25 * 1024 * 1024; // 25 MB

    private readonly IFileStorage _storage;
    private readonly TimeProvider _clock;

    public UploadAttachmentHandler(IFileStorage storage, TimeProvider clock)
    {
        _storage = storage;
        _clock = clock;
    }

    public async Task<Result<AttachmentPayload>> Handle(
        UploadAttachmentCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.FileName))
            return Result<AttachmentPayload>.Failure("File name is required.");
        if (string.IsNullOrWhiteSpace(request.ContentType))
            return Result<AttachmentPayload>.Failure("Content type is required.");
        if (request.Content is null)
            return Result<AttachmentPayload>.Failure("Content stream is required.");
        if (request.Content.Length > MaxAttachmentBytes)
            return Result<AttachmentPayload>.Failure(
                $"Attachments must be {MaxAttachmentBytes / (1024 * 1024)} MB or smaller.");

        var folder = $"attachments/{_clock.GetUtcNow():yyyy/MM/dd}";
        var metadata = new StoredFileMetadata(request.FileName, request.ContentType, folder);

        try
        {
            var stored = await _storage.UploadAsync(request.Content, metadata, cancellationToken);
            return Result<AttachmentPayload>.Success(new AttachmentPayload(
                FileName: request.FileName,
                ContentType: stored.ContentType,
                S3Uri: stored.Uri,
                SizeBytes: stored.SizeBytes,
                Caption: null));
        }
        catch (Exception ex)
        {
            return Result<AttachmentPayload>.Failure("Failed to upload attachment: " + ex.Message);
        }
    }
}
