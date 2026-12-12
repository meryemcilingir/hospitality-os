using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Http;

/// <summary>
/// One ProblemDetails shape for every error response: business failures (<see cref="ErrorHttpMapping"/>), unhandled
/// exceptions (500) and framework errors. Every response carries <c>traceId</c>, the W3C trace id shown in the
/// observability UI, so a user-reported error can be found in the traces.
/// </summary>
public static class ProblemDetailsSetup
{
    public const string TraceIdExtension = "traceId";
    public const string UnexpectedErrorCode = "server.unexpected_error";

    /// <summary>401: no or no valid credentials. The body is written by the status code pages after the challenge.</summary>
    public const string UnauthenticatedCode = "auth.unauthenticated";

    public static IServiceCollection AddHospitalityProblemDetails(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            problem.Extensions[TraceIdExtension] =
                Activity.Current?.TraceId.ToHexString() ?? context.HttpContext.TraceIdentifier;

            // Unhandled exceptions: a stable code for clients; no exception details ever leave the server.
            if (problem.Status == StatusCodes.Status500InternalServerError && !problem.Extensions.ContainsKey(ErrorHttpMapping.CodeExtension))
            {
                problem.Extensions[ErrorHttpMapping.CodeExtension] = UnexpectedErrorCode;
            }

            if (problem.Status == StatusCodes.Status401Unauthorized && !problem.Extensions.ContainsKey(ErrorHttpMapping.CodeExtension))
            {
                problem.Extensions[ErrorHttpMapping.CodeExtension] = UnauthenticatedCode;
            }
        });

        return services;
    }
}
