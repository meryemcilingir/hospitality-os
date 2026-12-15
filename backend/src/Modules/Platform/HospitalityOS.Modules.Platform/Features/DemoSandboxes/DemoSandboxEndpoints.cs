using System.Globalization;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.Modules.Platform.Infrastructure.Cloning;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace HospitalityOS.Modules.Platform.Features.DemoSandboxes;

/// <summary>A new sandbox. <see cref="Token"/> is the visitor's demo session secret: it is shown only here.</summary>
internal sealed record DemoSandboxResponse(Guid Id, string Token, DateTimeOffset ExpiresAt, DemoHotelResponse Hotel, DemoHotelResponse Sibling);

/// <summary>A hotel of the sandbox: its tenant, name and accent colours (<c>#RRGGBB</c>, light and dark theme).</summary>
internal sealed record DemoHotelResponse(Guid TenantId, string Name, string? AccentLight, string? AccentDark);

/// <summary>
/// Demo endpoints (rule T6): mapped only when <c>Demo:Enabled</c> is true, so they do not exist in any other
/// deployment; anonymous and rate-limited per client IP.
/// </summary>
internal static class DemoSandboxEndpoints
{
    public const string ExemptionReason = "Public demo: a visitor without an account starts a sandbox (ADR-0006); limited per IP and in total.";
    public const string UnavailableCode = "demo.unavailable";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        if (!endpoints.ServiceProvider.GetRequiredService<IOptions<DemoOptions>>().Value.Enabled)
        {
            return;
        }

        var demo = endpoints.MapGroup("/api/demo/sandboxes").WithTags("Demo");

        // POST /api/demo/sandboxes: 201 with the sandbox (both hotels cloned, dates on today), 429, 503 without templates.
        demo.MapPost(
                string.Empty,
                async (DemoSandboxes sandboxes, HttpContext http, CancellationToken cancellationToken) =>
                {
                    var created = await sandboxes.CreateAsync(cancellationToken);
                    if (created is null)
                    {
                        var problem = new ProblemDetails { Status = StatusCodes.Status503ServiceUnavailable, Detail = "The demo hotel is not available right now. Please try again later." };
                        problem.Extensions[ErrorHttpMapping.CodeExtension] = UnavailableCode;
                        return Results.Problem(problem);
                    }

                    http.Response.Headers["Server-Timing"] = string.Create(CultureInfo.InvariantCulture, $"sandbox;dur={created.Elapsed.TotalMilliseconds:F0}");
                    return Results.Created(
                        $"/api/demo/sandboxes/{created.Sandbox.Id}",
                        new DemoSandboxResponse(created.Sandbox.Id, created.Token, created.Sandbox.ExpiresAt, Hotel(created.Hotel), Hotel(created.Sibling)));
                })
            .WithName("CreateDemoSandbox")
            .Produces<DemoSandboxResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .RequireRateLimiting(RateLimitPolicies.DemoSandboxes)
            .AllowAnonymousWithoutPermission(ExemptionReason);
    }

    private static DemoHotelResponse Hotel(ClonedTenant tenant) => new(tenant.Id, tenant.Name, tenant.AccentLight, tenant.AccentDark);
}
