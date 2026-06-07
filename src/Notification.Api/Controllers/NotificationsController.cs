using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Notification.Application.Notifications.Commands.EnqueueNotification;
using Notification.Application.Notifications.Commands.UploadAttachment;
using Notification.Application.Notifications.Queries.GetNotificationStatus;

namespace Notification.Api.Controllers;

/// <summary>
/// Public HTTP surface for the notification platform.
///   POST /api/v1/notifications        — enqueue a new notification
///   GET  /api/v1/notifications/{id}   — fetch status
///   POST /api/v1/attachments          — upload a file to S3
/// </summary>
[ApiController]
[Authorize]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Produces("application/json")]
public sealed class NotificationsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<NotificationsController> _logger;

    public NotificationsController(IMediator mediator, ILogger<NotificationsController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>Enqueue a notification for asynchronous delivery.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(EnqueueNotificationResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Enqueue(
        [FromBody] EnqueueNotificationCommand command,
        CancellationToken ct)
    {
        var result = await _mediator.Send(command, ct);
        if (!result.IsSuccess)
        {
            _logger.LogWarning("Enqueue rejected: {Error}", result.Error);
            return Problem(
                title: "Failed to enqueue notification",
                detail: result.Error,
                statusCode: StatusCodes.Status400BadRequest);
        }

        return AcceptedAtAction(
            nameof(GetById),
            new { id = result.Value!.NotificationId, version = "1.0" },
            result.Value);
    }

    /// <summary>Fetch the current status of a notification by id or correlation id.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(NotificationStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        [FromRoute] Guid id, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new GetNotificationStatusQuery(NotificationId: id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new ProblemDetails { Title = "Not found", Detail = result.Error });
    }

    /// <summary>Fetch a notification by correlation id.</summary>
    [HttpGet("by-correlation/{correlationId}")]
    [ProducesResponseType(typeof(NotificationStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByCorrelationId(
        [FromRoute] string correlationId, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new GetNotificationStatusQuery(CorrelationId: correlationId), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new ProblemDetails { Title = "Not found", Detail = result.Error });
    }
}
