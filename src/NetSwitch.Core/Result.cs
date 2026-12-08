using NetSwitch.Core.Errors;

namespace NetSwitch.Core;

/// <summary>
/// Outcome of a service call: either Ok with a Value, or not Ok with an Error.
/// Services return this instead of throwing exceptions to the UI.
/// </summary>
public sealed record Result<T>(bool Ok, T? Value, AppError? Error)
{
    public static Result<T> Success(T value) => new(true, value, null);

    public static Result<T> Failure(AppError error) => new(false, default, error);

    public static Result<T> Failure(string code, string message, string? detail = null) =>
        new(false, default, new AppError(code, message, detail));
}
