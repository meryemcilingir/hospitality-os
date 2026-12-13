using HospitalityOS.Modules.PropertySetup.Domain.Floors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.PropertySetup.Infrastructure.Configurations;

internal sealed class FloorConfiguration : IEntityTypeConfiguration<Floor>
{
    public void Configure(EntityTypeBuilder<Floor> builder)
    {
        builder.ToTable("floors");
        builder.HasKey(floor => floor.Id);
        builder.Property(floor => floor.Id).ValueGeneratedNever();
        builder.Property(floor => floor.Name).HasMaxLength(Floor.NameMaxLength);

        // Every index on a tenant-scoped table starts with tenant_id (multi-tenancy.md §6).
        builder.HasIndex(floor => new { floor.TenantId, floor.PropertyId, floor.Number }).IsUnique();
    }
}
