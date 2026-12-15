using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Platform.Contracts;

/// <summary>
/// Names of the tenants and properties a signed-in user may choose from, for the property picker (ADR-0013 §9). The
/// only cross-tenant read of the registry: callable solely inside the tenant-less sign-in unit of work after the user
/// was verified (<c>DbSession.ActAsUserAsync</c>), and only for ids the caller took from that user's own memberships and
/// role assignments. Returns ids and names of active entries, nothing else.
/// </summary>
public interface ITenantDirectory
{
    /// <summary>
    /// The active tenants among <paramref name="tenants"/>, each with its active properties that are either listed in
    /// <paramref name="properties"/> or belong to a tenant listed in <paramref name="allPropertiesOf"/> (organisation-level
    /// roles cover every property). Ordered by name.
    /// </summary>
    /// <exception cref="InvalidOperationException">Called outside a tenant-less unit of work with a verified user.</exception>
    Task<IReadOnlyList<DirectoryTenant>> DescribeAsync(
        IReadOnlyCollection<TenantId> tenants,
        IReadOnlyCollection<TenantId> allPropertiesOf,
        IReadOnlyCollection<PropertyId> properties,
        CancellationToken cancellationToken);
}

/// <summary>
/// An active tenant and the properties of it that were asked for, with the tenant's accent colours (<c>#RRGGBB</c> for the
/// light and dark theme, either may be absent; task 2.9).
/// </summary>
public sealed record DirectoryTenant(TenantId Id, string Name, IReadOnlyList<DirectoryProperty> Properties, string? AccentLight = null, string? AccentDark = null);

/// <summary>An active property.</summary>
public sealed record DirectoryProperty(PropertyId Id, string Name);
