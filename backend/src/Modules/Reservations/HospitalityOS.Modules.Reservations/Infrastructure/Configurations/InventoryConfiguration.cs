using HospitalityOS.Modules.Reservations.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.Reservations.Infrastructure.Configurations;

internal sealed class InventoryConfiguration : IEntityTypeConfiguration<RoomTypeInventory>
{
    public void Configure(EntityTypeBuilder<RoomTypeInventory> builder)
    {
        // No check constraint for R1 itself: reality may violate it (M1) and must still be recorded.
        builder.ToTable("room_type_inventory", table => table.HasCheckConstraint(
            "ck_room_type_inventory_counts_not_negative",
            "physical_count >= 0 AND out_of_order >= 0 AND sold >= 0 AND blocked >= 0 AND overbooking_limit >= 0"));
        builder.HasKey(row => new { row.TenantId, row.RoomTypeId, row.Date });
        builder.Ignore(row => row.Available);

        // R1, optimistic concurrency (data-and-persistence.md §4.1): PostgreSQL's system column xmin as row version.
        builder.Property(row => row.RowVersion).IsRowVersion();

        builder.HasIndex(row => new { row.TenantId, row.PropertyId, row.Date });
    }
}
