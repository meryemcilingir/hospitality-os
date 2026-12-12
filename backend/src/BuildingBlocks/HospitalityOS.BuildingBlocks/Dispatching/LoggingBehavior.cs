using System.Diagnostics;
using HospitalityOS.BuildingBlocks.Results;
using Microsoft.Extensions.Logging;

namespace HospitalityOS.BuildingBlocks.Dispatching;

/// <summary>
/// Outermost behaviour: adds <c>Module</c> and <c>RequestName</c> to the log scope and logs the outcome with its
/// duration. Request content is never logged (personal data). Exceptions are not logged here: they propagate and are
/// logged once by the host (HTTP exception handler, background service), and recorded on the dispatcher span.
/// </summary>
internal sealed partial class LoggingBehavior<TRequest, TResult>(ILogger<LoggingBehavior<TRequest, TResult>> logger)
    : IPipelineBehavior<TRequest, TResult>
    where TRequest : IRequest<TResult>
    where TResult : Result
{
    public async Task<TResult> HandleAsync(
        TRequest request,
        Func<CancellationToken, Task<TResult>> continuation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(continuation);

        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["Module"] = RequestInfo<TRequest>.Module,
            ["RequestName"] = RequestInfo<TRequest>.Name,
        });

        var started = Stopwatch.GetTimestamp();
        var result = await continuation(cancellationToken).ConfigureAwait(false);
        var elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;

        if (result.IsSuccess)
        {
            LogSucceeded(logger, RequestInfo<TRequest>.Name, elapsedMs);
        }
        else
        {
            LogFailed(logger, RequestInfo<TRequest>.Name, result.Error.Code, result.Error.Type, elapsedMs);
        }

        return result;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "{RequestName} succeeded in {ElapsedMs:0.0} ms")]
    private static partial void LogSucceeded(ILogger logger, string requestName, double elapsedMs);

    // Expected business failures are Information, not Warning: they are normal outcomes (docs/01-architecture/observability-and-testing.md §1).
    [LoggerMessage(Level = LogLevel.Information, Message = "{RequestName} failed with {ErrorCode} ({ErrorType}) in {ElapsedMs:0.0} ms")]
    private static partial void LogFailed(ILogger logger, string requestName, string errorCode, ErrorType errorType, double elapsedMs);
}
