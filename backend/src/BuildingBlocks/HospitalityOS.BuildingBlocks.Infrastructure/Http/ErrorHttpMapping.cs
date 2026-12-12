using HospitalityOS.BuildingBlocks.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Http;

/// <summary>
/// Maps <see cref="Result"/> to HTTP for Minimal API endpoints. Failures become RFC 9457 ProblemDetails with
/// <c>code</c> (always), <c>errors</c> (validation field errors) and <c>traceId</c> (added by
/// <see cref="ProblemDetailsSetup"/>). Handlers never deal with HTTP.
/// </summary>
public static class ErrorHttpMapping
{
    public const string CodeExtension = "code";
    public const string ErrorsExtension = "errors";

    /// <summary>HTTP status for each error category. Changing it is an API contract change.</summary>
    public static int StatusCodeFor(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.BusinessRule => StatusCodes.Status422UnprocessableEntity,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown error type."),
    };

    public static ProblemHttpResult ToProblem(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        // Title and type are filled from the status code by ASP.NET Core (RFC 9110 links); detail is the error message.
        var problem = new ProblemDetails
        {
            Status = StatusCodeFor(error.Type),
            Detail = error.Message,
        };
        problem.Extensions[CodeExtension] = error.Code;
        if (error.FieldErrors.Count > 0)
        {
            problem.Extensions[ErrorsExtension] = error.FieldErrors;
        }

        return TypedResults.Problem(problem);
    }

    /// <summary>Success → 204 No Content.</summary>
    public static Results<NoContent, ProblemHttpResult> ToHttpResult(this Result result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.IsSuccess ? TypedResults.NoContent() : result.Error.ToProblem();
    }

    /// <summary>Success → 200 OK with the value.</summary>
    public static Results<Ok<TValue>, ProblemHttpResult> ToHttpResult<TValue>(this Result<TValue> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error.ToProblem();
    }

    /// <summary>Success → whatever <paramref name="onSuccess"/> returns (e.g. 201 Created with a location).</summary>
    public static Results<TSuccess, ProblemHttpResult> ToHttpResult<TValue, TSuccess>(
        this Result<TValue> result,
        Func<TValue, TSuccess> onSuccess)
        where TSuccess : IResult
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(onSuccess);
        return result.IsSuccess ? onSuccess(result.Value) : result.Error.ToProblem();
    }
}
