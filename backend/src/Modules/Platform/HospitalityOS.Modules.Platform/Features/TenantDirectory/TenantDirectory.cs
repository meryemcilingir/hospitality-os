using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Platform.Contracts;
using HospitalityOS.Modules.Platform.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Platform.Features.TenantDirectory;

/// <summary>
/// <see cref="ITenantDirectory"/> over the migration-owned function <c>platform.directory_names</c> (SECURITY DEFINER,
/// ADR-0013 §9). <c>platform.tenants</c> and <c>platform.properties</c> stay under forced RLS for the application role;
/// only this function reads them across tenants, and only for the ids passed in, and only while <c>app.user_id</c> is
/// set and <c>app.tenant_id</c> is not (the verified sign-in unit of work).
/// </summary>
internal sealed class TenantDirectory(PlatformDbContext db, DbSession session) : ITenantDirectory
{
    public async Task<IReadOnlyList<DirectoryTenant>> DescribeAsync(
        IReadOnlyCollection<TenantId> tenants,
        IReadOnlyCollection<TenantId> allPropertiesOf,
        IReadOnlyCollection<PropertyId> properties,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenants);
        ArgumentNullException.ThrowIfNull(allPropertiesOf);
        ArgumentNullException.ThrowIfNull(properties);

        // Fail closed in code as well as in SQL: only the verified sign-in flow may look across tenants.
        if (!session.IsTenantless || session.ActingUserId is null)
        {
            throw new InvalidOperationException(
                "The tenant directory is only available in a tenant-less unit of work after the user was verified (ADR-0013).");
        }

        if (tenants.Count == 0)
        {
            return [];
        }

        var tenantIds = tenants.Select(id => id.Value).Distinct().ToArray();
        var orgTenantIds = allPropertiesOf.Select(id => id.Value).Distinct().ToArray();
        var propertyIds = properties.Select(id => id.Value).Distinct().ToArray();

        var rows = await db.Database
            .SqlQuery<DirectoryRow>(
                $"SELECT kind, id, tenant_id, name, accent_light, accent_dark FROM platform.directory_names({tenantIds}, {orgTenantIds}, {propertyIds})")
            .ToListAsync(cancellationToken);

        return
        [
            .. rows
                .Where(row => row.Kind == DirectoryRow.TenantKind)
                .OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(row => row.Id)
                .Select(tenant => new DirectoryTenant(
                    new TenantId(tenant.Id),
                    tenant.Name,
                    [
                        .. rows
                            .Where(row => row.Kind == DirectoryRow.PropertyKind && row.TenantId == tenant.Id)
                            .OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)
                            .ThenBy(row => row.Id)
                            .Select(property => new DirectoryProperty(new PropertyId(property.Id), property.Name)),
                    ],
                    tenant.AccentLight,
                    tenant.AccentDark)),
        ];
    }

    /// <summary>One row of <c>platform.directory_names</c>.</summary>
    internal sealed record DirectoryRow(string Kind, Guid Id, Guid TenantId, string Name, string? AccentLight, string? AccentDark)
    {
        public const string TenantKind = "tenant";
        public const string PropertyKind = "property";
    }
}
