using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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

/// <summary>
/// Answers authorization failures with the API's ProblemDetails shape: a missing tenant becomes 403
/// <c>tenant.context_missing</c>; everything else (challenge → 401, other forbids) keeps the default behaviour, whose
/// empty responses are turned into ProblemDetails by the status code pages.
/// </summary>
internal sealed class ProblemDetailsAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authorizeResult);

        if (authorizeResult.Forbidden
            && authorizeResult.AuthorizationFailure?.FailedRequirements.OfType<TenantContextRequirement>().Any() == true)
        {
            return TenantErrors.ContextMissing.ToProblem().ExecuteAsync(context);
        }

        return _default.HandleAsync(next, context, policy, authorizeResult);
    }
}

public static class TenantAuthorizationServiceCollectionExtensions
{
    /// <summary>
    /// Authorization with a fail-closed fallback policy: an endpoint without its own authorization metadata requires an
    /// authenticated caller (else 401) with a tenant context (else 403 <c>tenant.context_missing</c>). Infrastructure
    /// probes opt out with <c>AllowAnonymous()</c>. Pair with <c>UseAuthorization()</c> right after <c>UseTenantContext()</c>.
    /// </summary>
    public static IServiceCollection AddTenantAuthorization(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(TenantContextRequirement.Instance)
            .Build());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAuthorizationHandler, TenantContextAuthorizationHandler>());
        services.Replace(ServiceDescriptor.Singleton<IAuthorizationMiddlewareResultHandler, ProblemDetailsAuthorizationResultHandler>());

        return services;
    }
}
