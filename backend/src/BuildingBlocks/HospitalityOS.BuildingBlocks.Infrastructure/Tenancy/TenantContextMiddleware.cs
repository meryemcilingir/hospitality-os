using System.Diagnostics;
using System.Security.Claims;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Tenancy;

/// <summary>
/// Step 3 of the request lifecycle (docs/01-architecture/architecture-overview.md §4): sets the scope's
/// <see cref="TenantContext"/> from the authenticated user's <c>tid</c>/<c>pid</c> claims — never from the URL or body — and
/// adds <c>UserId</c>, <c>TenantId</c> and <c>PropertyId</c> to the log scope and the request span.
/// </summary>
/// <remarks>
/// Fails closed: an anonymous caller, a missing <c>tid</c>, or a malformed/duplicated claim leaves the context empty.
/// The fallback authorization policy then refuses the request (401 or 403 <c>tenant.context_missing</c>, see
/// <see cref="TenantContextRequirement"/>); any tenant-scoped database access that still happens throws
/// <see cref="MissingTenantContextException"/>.
/// </remarks>
internal sealed partial class TenantContextMiddleware(RequestDelegate next, ILogger<TenantContextMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext httpContext, TenantContext tenantContext, ICurrentUser currentUser)
    {
        var scopeValues = new Dictionary<string, object?>();

        // The user id is pseudonymous (no personal data) and makes a user's requests traceable across tenants.
        if (currentUser.UserId is { } userId)
        {
            scopeValues["UserId"] = userId.ToString();
            Activity.Current?.SetTag("hospitalityos.user_id", userId.ToString());
        }

        if (TryResolve(httpContext.User, out var tenantId, out var propertyId))
        {
            tenantContext.Set(tenantId, propertyId);
            scopeValues["TenantId"] = tenantId.ToString();
            scopeValues["PropertyId"] = propertyId?.ToString();
            Activity.Current?.SetTag("hospitalityos.tenant_id", tenantId.ToString());
            Activity.Current?.SetTag("hospitalityos.property_id", propertyId?.ToString());
        }

        using var scope = scopeValues.Count > 0 ? logger.BeginScope(scopeValues) : null;
        await next(httpContext);
    }

    private bool TryResolve(ClaimsPrincipal user, out TenantId tenantId, out PropertyId? propertyId)
    {
        tenantId = default;
        propertyId = null;

        if (user.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var tenantClaims = user.FindAll(TenantClaimTypes.TenantId).ToList();
        if (tenantClaims.Count == 0)
        {
            return false;
        }

        var propertyClaims = user.FindAll(TenantClaimTypes.PropertyId).ToList();
        if (tenantClaims.Count > 1 || propertyClaims.Count > 1
            || !TryParseId(tenantClaims[0].Value, out var tenantGuid)
            || (propertyClaims.Count == 1 && !TryParseId(propertyClaims[0].Value, out _)))
        {
            // A signed token never looks like this: a bug or tampering. Leave the context empty.
            LogInvalidTenantClaims(logger);
            return false;
        }

        tenantId = new TenantId(tenantGuid);
        if (propertyClaims.Count == 1)
        {
            propertyId = new PropertyId(Guid.Parse(propertyClaims[0].Value));
        }

        return true;
    }

    private static bool TryParseId(string value, out Guid id) => Guid.TryParse(value, out id) && id != Guid.Empty;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Authenticated request with invalid tenant claims; tenant context left empty")]
    private static partial void LogInvalidTenantClaims(ILogger logger);
}

public static class TenantContextApplicationBuilderExtensions
{
    /// <summary>Adds <see cref="TenantContextMiddleware"/>. Place it right after <c>UseAuthentication()</c>.</summary>
    public static IApplicationBuilder UseTenantContext(this IApplicationBuilder app) => app.UseMiddleware<TenantContextMiddleware>();
}
