using MediatR;
using Notification.Application.Common;
using Notification.Application.Messaging;

namespace Notification.Application.Notifications.Commands.UploadAttachment;

public sealed record UploadAttachmentCommand(
    string FileName,
    string ContentType,
    Stream Content) : IRequest<Result<AttachmentPayload>>;
