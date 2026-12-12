using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Auditing;

/// <summary>
/// Schema <c>audit</c> (data-and-persistence.md §1). Owns the migrations and the read side; entries are written by
/// <see cref="AuditSaveChangesInterceptor"/> with SQL on the unit of work's connection.
/// </summary>
internal sealed class AuditDbContext(DbContextOptions<AuditDbContext> options, ITenantContext tenantContext)
    : ModuleDbContext(options, tenantContext)
{
    public const string Schema = "audit";

    public DbSet<AuditLogEntry> Entries => Set<AuditLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<AuditLogEntry>(entry =>
        {
            entry.ToTable("audit_logs");

            // The partition key must be part of the primary key of a partitioned table.
            entry.HasKey(item => new { item.Id, item.OccurredAt });
            entry.Property(item => item.Action).HasMaxLength(32);
            entry.Property(item => item.EntityType).HasMaxLength(128);
            entry.Property(item => item.EntityId).HasMaxLength(256);
            entry.Property(item => item.Before).HasColumnType("jsonb");
            entry.Property(item => item.After).HasColumnType("jsonb");
            entry.Property(item => item.Ip).HasMaxLength(64);
            entry.Property(item => item.UserAgent).HasMaxLength(512);
            entry.Property(item => item.CorrelationId).HasMaxLength(64);
            entry.HasIndex(item => new { item.TenantId, item.OccurredAt });
            entry.HasIndex(item => new { item.TenantId, item.EntityType, item.EntityId });
            entry.HasQueryFilter(item => item.TenantId == CurrentTenantId);
        });
    }
}

/// <summary>Design time only (<c>dotnet ef migrations add … --context AuditDbContext</c>); never opens the placeholder.</summary>
internal sealed class AuditDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AuditDbContext>
{
    public AuditDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AuditDbContext>();
        ModuleDbContextOptions.Configure(options, "Host=localhost;Database=design_time", AuditDbContext.Schema);
        return new AuditDbContext(options.Options, new TenantContext());
    }
}
