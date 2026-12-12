using HospitalityOS.Modules.Platform.Domain.Properties;
using HospitalityOS.Modules.Platform.Domain.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.Platform.Infrastructure.Configurations;

internal sealed class PropertyConfiguration : IEntityTypeConfiguration<Property>
{
    public void Configure(EntityTypeBuilder<Property> builder)
    {
        builder.ToTable("properties");
        builder.HasKey(property => property.Id);
        builder.Property(property => property.Id).ValueGeneratedNever();
        builder.Property(property => property.Name).HasMaxLength(Property.NameMaxLength);
        builder.Property(property => property.Status).HasConversion<string>().HasMaxLength(32);

        builder.HasOne<Tenant>().WithMany().HasForeignKey(property => property.TenantId).OnDelete(DeleteBehavior.Restrict);

        // Every index on a tenant-scoped table starts with tenant_id (docs/01-architecture/multi-tenancy.md §6).
        builder.HasIndex(property => new { property.TenantId, property.Id });
    }
}
