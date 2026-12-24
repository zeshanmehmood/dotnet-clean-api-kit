namespace CleanApiKit.Api.Common.Results;

public sealed record Error(
    string Code,
    string Message,
    ErrorType Type,
    IReadOnlyDictionary<string, string[]>? FieldErrors = null)
{
    public static Error Validation(
        string message,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null,
        string code = "validation_error") =>
        new(code, message, ErrorType.Validation, fieldErrors);

    public static Error NotFound(string message, string code = "not_found") =>
        new(code, message, ErrorType.NotFound);

    public static Error Conflict(string message, string code = "conflict") =>
        new(code, message, ErrorType.Conflict);

    public static Error Unauthorized(string message, string code = "unauthorized") =>
        new(code, message, ErrorType.Unauthorized);

    public static Error Failure(string message, string code = "failure") =>
        new(code, message, ErrorType.Failure);
}
