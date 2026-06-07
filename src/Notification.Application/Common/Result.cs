namespace Notification.Application.Common;

/// <summary>
/// Lightweight Result type for application services. We avoid pulling in
/// FluentResults or OneOf to keep the dependency surface small.
/// </summary>
public readonly record struct Result<T>(bool IsSuccess, T? Value, string? Error)
{
    public static Result<T> Success(T value) => new(true, value, null);
    public static Result<T> Failure(string error) => new(false, default, error);
}
