using FluentValidation;
using Notification.Application.Messaging;

namespace Notification.Application.Notifications.Commands.EnqueueNotification;

public sealed class EnqueueNotificationValidator : AbstractValidator<EnqueueNotificationCommand>
{
    public EnqueueNotificationValidator()
    {
        RuleFor(x => x.Channel)
            .IsInEnum()
            .NotEqual(Domain.Enums.NotificationChannel.Unknown)
            .WithMessage("A delivery channel must be specified.");

        RuleFor(x => x.Destination)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(x => x.Content)
            .NotNull()
            .MaximumLength(4096);

        RuleFor(x => x.TenantId)
            .MaximumLength(64)
            .When(x => !string.IsNullOrWhiteSpace(x.TenantId));

        RuleFor(x => x.Attachments)
            .NotNull()
            .Must(list => list!.Count <= 10)
            .WithMessage("At most 10 attachments are supported per notification.")
            .When(x => x.Attachments is not null);

        RuleForEach(x => x.Attachments!)
            .SetValidator(new AttachmentPayloadValidator())
            .When(x => x.Attachments is not null);
    }
}

public sealed class AttachmentPayloadValidator : AbstractValidator<AttachmentPayload>
{
    public AttachmentPayloadValidator()
    {
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.ContentType).NotEmpty().MaximumLength(128);
        RuleFor(x => x.S3Uri).NotEmpty().MaximumLength(2048);
    }
}
