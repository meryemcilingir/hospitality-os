namespace HospitalityOS.BuildingBlocks.Tenancy;

/// <summary>
/// The tenant (and active property) the current unit of work runs for (docs/01-architecture/multi-tenancy.md §3).
/// Resolved server-side: from token claims for HTTP requests, from the message envelope for consumers and jobs.
/// Never taken from a URL or request body.
/// </summary>
/// <remarks>
/// An empty context is valid (anonymous and platform requests) but every tenant-scoped database access then fails
/// closed with <see cref="MissingTenantContextException"/> (rule T1): there is no "all tenants" fallback.
/// </remarks>
public interface ITenantContext
{
    /// <summary>The tenant, or <see langword="null"/> when the caller has none.</summary>
    TenantId? TenantId { get; }

    /// <summary>The active property, or <see langword="null"/> for organisation-level callers.</summary>
    PropertyId? PropertyId { get; }

    /// <summary>The tenant, or <see cref="MissingTenantContextException"/> when there is none.</summary>
    TenantId RequireTenantId() => TenantId ?? throw new MissingTenantContextException();
}
