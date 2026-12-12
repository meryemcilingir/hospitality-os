using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.AspNetCore.Authorization;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Tenancy;

/// <summary>
/// The caller's request has a tenant context, i.e. its token carried one valid <c>tid</c> (and at most one valid
/// <c>pid</c>), as resolved by <see cref="TenantContextMiddleware"/>.
/// </summary>
/// <remarks>
/// Part of the fallback policy and of every permission policy: a tenant-scoped endpoint refuses a caller without a
/// tenant at the HTTP edge (403 <c>tenant.context_missing</c>) instead of failing deep in the unit of work. Code that
/// still reaches the database without a tenant is a bug and keeps throwing <see cref="MissingTenantContextException"/>
/// (500).
/// </remarks>
public sealed class TenantContextRequirement : IAuthorizationRequirement
{
    public static readonly TenantContextRequirement Instance = new();

    private TenantContextRequirement()
    {
    }
}

/// <summary>Errors of the tenant edge check.</summary>
public static class TenantErrors
{
    /// <summary>Authenticated, but without a valid tenant (missing, malformed or duplicated <c>tid</c>/<c>pid</c>).</summary>
    public static readonly Error ContextMissing = Error.Forbidden(
        "tenant.context_missing",
        "The access token does not carry a valid tenant for this request.");
}

/// <summary>Succeeds when the scope's <see cref="ITenantContext"/> has a tenant. Scoped: reads the request's context.</summary>
internal sealed class TenantContextAuthorizationHandler(ITenantContext tenantContext) : AuthorizationHandler<TenantContextRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, TenantContextRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (tenantContext.TenantId is not null)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
