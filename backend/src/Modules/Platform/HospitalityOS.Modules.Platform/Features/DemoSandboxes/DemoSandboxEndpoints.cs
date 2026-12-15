using System.Globalization;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.Modules.Platform.Contracts;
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
/// <summary>An open sandbox: when it resets and its two hotels.</summary>
internal sealed record DemoSandboxStatusResponse(Guid Id, DateTimeOffset ExpiresAt, DemoHotelResponse Hotel, DemoHotelResponse Sibling);

internal static class DemoSandboxEndpoints
{
    /// <summary>The visitor's demo token travels in this header (never in the URL, so it stays out of logs).</summary>
    public const string TokenHeader = "X-Demo-Token";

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

        // GET /api/demo/sandboxes/{id} (X-Demo-Token): expiry and hotels, for the demo shell's banner; 404 otherwise.
        demo.MapGet(
                "/{sandboxId:guid}",
                async (Guid sandboxId, HttpContext http, IDemoSandboxAccess access, DemoSandboxes sandboxes, CancellationToken cancellationToken) =>
                {
                    if (await access.VerifyAsync(sandboxId, http.Request.Headers[TokenHeader], cancellationToken) is not { } grant)
                    {
                        return NotFound();
                    }

                    var (hotel, sibling) = await sandboxes.DescribeAsync(grant.Hotel.Value, grant.Sibling.Value, cancellationToken);
                    return Results.Ok(new DemoSandboxStatusResponse(sandboxId, grant.ExpiresAt, Hotel(hotel), Hotel(sibling)));
                })
            .WithName("GetDemoSandbox")
            .Produces<DemoSandboxStatusResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .AllowAnonymousWithoutPermission(ExemptionReason);

        // GET /api/demo/sandboxes/{id}/diagnostics/rls (X-Demo-Token): the isolation playground's read-only SQL as hos_app
        // without a tenant context (0 rows) and in the visitor's hotel (task 2.11).
        demo.MapGet(
                "/{sandboxId:guid}/diagnostics/rls",
                async (Guid sandboxId, HttpContext http, IDemoSandboxAccess access, RlsDiagnostic diagnostic, CancellationToken cancellationToken) =>
                    await access.VerifyAsync(sandboxId, http.Request.Headers[TokenHeader], cancellationToken) is { } grant
                        ? Results.Ok(await diagnostic.RunAsync(grant.Hotel.Value, cancellationToken))
                        : NotFound())
            .WithName("RunDemoRlsDiagnostic")
            .Produces<RlsDiagnosticResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .AllowAnonymousWithoutPermission(ExemptionReason);

        // DELETE /api/demo/sandboxes/{id} (X-Demo-Token): "Reset" — the sandbox and both hotels are deleted now; 204/404.
        demo.MapDelete(
                "/{sandboxId:guid}",
                async (Guid sandboxId, HttpContext http, IDemoSandboxAccess access, DemoSandboxes sandboxes, CancellationToken cancellationToken) =>
                {
                    if (await access.VerifyAsync(sandboxId, http.Request.Headers[TokenHeader], cancellationToken) is not { } grant)
                    {
                        return NotFound();
                    }

                    await sandboxes.DeleteAsync(new DemoSandbox(sandboxId, grant.Hotel.Value, grant.Sibling.Value, default, grant.ExpiresAt), "reset", cancellationToken);
                    return Results.NoContent();
                })
            .WithName("DeleteDemoSandbox")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .AllowAnonymousWithoutPermission(ExemptionReason);
    }

    /// <summary>The same answer for an unknown sandbox, a wrong token and an expired sandbox.</summary>
    public static IResult NotFound()
    {
        var problem = new ProblemDetails { Status = StatusCodes.Status404NotFound, Detail = "This demo hotel no longer exists. Start a new one." };
        problem.Extensions[ErrorHttpMapping.CodeExtension] = "demo.sandbox_not_found";
        return Results.Problem(problem);
    }

    private static DemoHotelResponse Hotel(ClonedTenant tenant) => new(tenant.Id, tenant.Name, tenant.AccentLight, tenant.AccentDark);
}
