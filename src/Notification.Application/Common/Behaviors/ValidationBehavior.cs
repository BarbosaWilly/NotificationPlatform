using FluentValidation;
using MediatR;
using Notification.Application.Common;

namespace Notification.Application.Common.Behaviors;

/// <summary>
/// Runs every validator registered for a request before the handler
/// runs. Returns a failed Result instead of throwing, so controllers
/// can map validation issues to a 400 response uniformly.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;

    public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators)
    {
        _validators = validators;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!_validators.Any())
            return await next();

        var context = new ValidationContext<TRequest>(request);
        var failures = (await Task.WhenAll(
                _validators.Select(v => v.ValidateAsync(context, cancellationToken))))
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToList();

        if (failures.Count == 0)
            return await next();

        var message = string.Join("; ", failures.Select(f => f.ErrorMessage));

        // We expect handlers to return Result<T> for commands/queries that
        // can fail. For other TResponse types we fall back to throwing.
        if (typeof(TResponse).IsGenericType
            && typeof(TResponse).GetGenericTypeDefinition() == typeof(Result<>))
        {
            return (TResponse)Activator.CreateInstance(
                typeof(TResponse),
                true,
                default!,
                "Validation failed: " + message)!;
        }

        throw new ValidationException(message);
    }
}
