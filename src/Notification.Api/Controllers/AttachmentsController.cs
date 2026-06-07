using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Notification.Application.Notifications.Commands.UploadAttachment;

namespace Notification.Api.Controllers;

/// <summary>
/// Multipart upload endpoint so callers don't have to talk to S3
/// directly. Returns an s3:// URI that can be embedded in
/// EnqueueNotificationCommand.
/// </summary>
[ApiController]
[Authorize]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public sealed class AttachmentsController : ControllerBase
{
    private const long MaxFileBytes = 25L * 1024 * 1024;

    private readonly IMediator _mediator;

    public AttachmentsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost]
    [RequestSizeLimit(MaxFileBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxFileBytes)]
    [ProducesResponseType(typeof(UploadResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Upload(
        [FromForm] IFormFile file,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new ProblemDetails { Title = "No file uploaded." });
        if (file.Length > MaxFileBytes)
            return BadRequest(new ProblemDetails
            {
                Title = "File too large.",
                Detail = $"Max allowed size is {MaxFileBytes / (1024 * 1024)} MB."
            });

        await using var stream = file.OpenReadStream();
        var result = await _mediator.Send(
            new UploadAttachmentCommand(file.FileName, file.ContentType, stream), ct);

        if (!result.IsSuccess)
            return BadRequest(new ProblemDetails { Title = "Upload failed", Detail = result.Error });

        return Created($"/attachments/{Uri.EscapeDataString(result.Value!.S3Uri)}",
            new UploadResponse(
                result.Value!.FileName,
                result.Value!.ContentType,
                result.Value!.S3Uri,
                result.Value!.SizeBytes));
    }
}

public sealed record UploadResponse(
    string FileName,
    string ContentType,
    string S3Uri,
    long SizeBytes);
