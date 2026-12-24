using Microsoft.AspNetCore.Mvc;

namespace CleanApiKit.Api.Common.Results;

public static class ResultHttpExtensions
{
    public static IResult ToHttpResult(this Result result, HttpContext httpContext) =>
        result.Match(
            onSuccess: static () => TypedResults.NoContent(),
            onFailure: error => ToProblemResult(error, httpContext));

    public static IResult ToHttpResult<T>(this Result<T> result, HttpContext httpContext) =>
        result.Match(
            onSuccess: static value => TypedResults.Ok(value),
            onFailure: error => ToProblemResult(error, httpContext));

    public static IResult ToHttpResult<T>(
        this Result<T> result,
        HttpContext httpContext,
        Func<T, IResult> onSuccess) =>
        result.Match(
            onSuccess: onSuccess,
            onFailure: error => ToProblemResult(error, httpContext));

    private static IResult ToProblemResult(Error error, HttpContext httpContext)
    {
        var traceId = httpContext.TraceIdentifier;
        var statusCode = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError
        };

        if (error.Type == ErrorType.Validation)
        {
            var errors = error.FieldErrors is null
                ? new Dictionary<string, string[]>()
                : error.FieldErrors.ToDictionary(static pair => pair.Key, static pair => pair.Value);

            var validationProblem = new HttpValidationProblemDetails(errors)
            {
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
                Title = "One or more validation errors occurred.",
                Status = statusCode,
                Detail = error.Message,
                Instance = httpContext.Request.Path
            };
            validationProblem.Extensions["code"] = error.Code;
            validationProblem.Extensions["traceId"] = traceId;
            return TypedResults.Json(
                validationProblem,
                statusCode: statusCode,
                contentType: "application/problem+json");
        }

        var problem = new ProblemDetails
        {
            Type = error.Type switch
            {
                ErrorType.NotFound => "https://tools.ietf.org/html/rfc9110#section-15.5.5",
                ErrorType.Conflict => "https://tools.ietf.org/html/rfc9110#section-15.5.10",
                ErrorType.Unauthorized => "https://tools.ietf.org/html/rfc9110#section-15.5.2",
                _ => "https://tools.ietf.org/html/rfc9110#section-15.6.1"
            },
            Title = error.Type switch
            {
                ErrorType.NotFound => "Not Found",
                ErrorType.Conflict => "Conflict",
                ErrorType.Unauthorized => "Unauthorized",
                _ => "An error occurred while processing your request."
            },
            Status = statusCode,
            Detail = error.Message,
            Instance = httpContext.Request.Path
        };
        problem.Extensions["code"] = error.Code;
        problem.Extensions["traceId"] = traceId;

        return TypedResults.Json(
            problem,
            statusCode: statusCode,
            contentType: "application/problem+json");
    }
}
