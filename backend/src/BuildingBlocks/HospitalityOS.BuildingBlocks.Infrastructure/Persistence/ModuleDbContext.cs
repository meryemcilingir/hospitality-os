using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Base of every module DbContext (one per module, mapped to the module's schema). Provides the tenant of the scope
/// for global query filters (rule T1, application layer) and the converters for the shared strongly typed ids.
/// </summary>
/// <remarks>
/// Query filters are declared in the module's <c>OnModelCreating</c> against <see cref="CurrentTenantId"/>, e.g.
/// <c>HasQueryFilter(p =&gt; p.TenantId == CurrentTenantId)</c>. EF Core evaluates it per query, so a missing tenant
/// compares with <c>NULL</c> and matches no row (fail closed). RLS (T2) is the independent second layer.
/// </remarks>
public abstract class ModuleDbContext : DbContext
{
    private readonly ITenantContext _tenantContext;

    protected ModuleDbContext(DbContextOptions options, ITenantContext tenantContext)
        : base(options)
    {
        _tenantContext = tenantContext;

        // EF Core skips the transaction for single-statement saves by default. Always opening one means every write
        // outside the dispatcher's unit of work also passes TenantTransactionInterceptor (SET LOCAL app.tenant_id).
        Database.AutoTransactionBehavior = AutoTransactionBehavior.Always;
    }

    /// <summary>The scope's tenant; <see langword="null"/> matches nothing in tenant filters.</summary>
    protected TenantId? CurrentTenantId => _tenantContext.TenantId;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        configurationBuilder.Properties<TenantId>().HaveConversion<TenantIdConverter>();
        configurationBuilder.Properties<PropertyId>().HaveConversion<PropertyIdConverter>();
        configurationBuilder.Properties<UserId>().HaveConversion<UserIdConverter>();
    }
}
