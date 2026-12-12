using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Idempotency;

/// <summary>
/// Schema <c>idempotency</c>: the cross-cutting <c>idempotency_records</c> table (entities.md, infrastructure tables).
/// Owns the migrations only; the behaviour reads and writes with SQL on the unit of work's connection.
/// </summary>
internal sealed class IdempotencyDbContext(DbContextOptions<IdempotencyDbContext> options, ITenantContext tenantContext)
    : ModuleDbContext(options, tenantContext)
{
    public const string Schema = "idempotency";

    public DbSet<IdempotencyRecord> Records => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<IdempotencyRecord>(record =>
        {
            record.ToTable("idempotency_records");
            record.HasKey(item => item.Id);
            record.Property(item => item.Id).ValueGeneratedNever();
            record.Property(item => item.Key).HasMaxLength(BuildingBlocks.Idempotency.IdempotencyKey.MaxLength);
            record.Property(item => item.RequestType).HasMaxLength(IdempotencyRecord.RequestTypeMaxLength);
            record.Property(item => item.RequestHash).HasMaxLength(IdempotencyRecord.RequestHashLength);
            record.Property(item => item.Response).HasColumnType("jsonb");
            record.HasIndex(item => new { item.TenantId, item.Key }).IsUnique();
            record.HasIndex(item => new { item.TenantId, item.ExpiresAt });
            record.HasQueryFilter(item => item.TenantId == CurrentTenantId);
        });
    }
}

/// <summary>Design time only (<c>dotnet ef migrations add … --context IdempotencyDbContext</c>); never opens the placeholder.</summary>
internal sealed class IdempotencyDbContextDesignTimeFactory : IDesignTimeDbContextFactory<IdempotencyDbContext>
{
    public IdempotencyDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<IdempotencyDbContext>();
        ModuleDbContextOptions.Configure(options, "Host=localhost;Database=design_time", IdempotencyDbContext.Schema);
        return new IdempotencyDbContext(options.Options, new TenantContext());
    }
}
