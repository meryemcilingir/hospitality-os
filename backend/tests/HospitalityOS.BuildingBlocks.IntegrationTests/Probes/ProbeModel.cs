using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.BuildingBlocks.IntegrationTests.Probes;

/// <summary>An audited entity with one secret property that must never reach the audit log.</summary>
[Audited]
internal sealed class ProbeRoom
{
    public Guid Id { get; set; }

    public TenantId TenantId { get; set; }

    public string Number { get; set; } = string.Empty;

    [NotAudited]
    public string Secret { get; set; } = string.Empty;
}

/// <summary>A not audited entity, written by the idempotent probe commands.</summary>
internal sealed class ProbeCharge
{
    public Guid Id { get; set; }

    public TenantId TenantId { get; set; }

    public Guid Reference { get; set; }

    public decimal Amount { get; set; }
}

internal sealed class ProbeDbContext(DbContextOptions<ProbeDbContext> options, ITenantContext tenantContext)
    : ModuleDbContext(options, tenantContext)
{
    public const string Schema = "audit_probe";

    public DbSet<ProbeRoom> Rooms => Set<ProbeRoom>();

    public DbSet<ProbeCharge> Charges => Set<ProbeCharge>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<ProbeRoom>().ToTable("rooms").HasQueryFilter(room => room.TenantId == CurrentTenantId);
        modelBuilder.Entity<ProbeCharge>().ToTable("charges").HasQueryFilter(charge => charge.TenantId == CurrentTenantId);
    }
}
