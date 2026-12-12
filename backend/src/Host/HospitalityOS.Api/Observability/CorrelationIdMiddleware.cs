using System.Diagnostics;
using System.Text.RegularExpressions;

namespace HospitalityOS.Api.Observability;

/// <summary>
/// Step 1 of the request lifecycle (architecture-overview.md §4): reads <c>X-Correlation-Id</c> or creates one, puts
/// it in the log scope (<c>CorrelationId</c>) and on the current span, and echoes it in the response.
/// Untrusted input: values that are too long or contain unexpected characters are replaced, never logged.
/// </summary>
internal sealed partial class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";
    public const string LogProperty = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();
        var correlationId = IsValid(incoming) ? incoming : Guid.NewGuid().ToString("N");

        context.Response.Headers[HeaderName] = correlationId;
        Activity.Current?.SetTag("hospitalityos.correlation_id", correlationId);

        using (logger.BeginScope(new Dictionary<string, object> { [LogProperty] = correlationId }))
        {
            await next(context);
        }
    }

    private static bool IsValid(string value) => value.Length is > 0 and <= 64 && SafeValue().IsMatch(value);

    [GeneratedRegex("^[A-Za-z0-9._-]+$")]
    private static partial Regex SafeValue();
}
