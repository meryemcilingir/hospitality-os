using HospitalityOS.Modules.PropertySetup.Domain.RoomTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.PropertySetup.Infrastructure.Configurations;

internal sealed class RoomTypeConfiguration : IEntityTypeConfiguration<RoomType>
{
    public void Configure(EntityTypeBuilder<RoomType> builder)
    {
        builder.ToTable("room_types", table => table.HasCheckConstraint(
            "ck_room_types_occupancy",
            $"base_occupancy >= 1 AND base_occupancy <= max_occupancy AND max_occupancy <= {RoomType.MaxGuests}"));
        builder.HasKey(roomType => roomType.Id);
        builder.Property(roomType => roomType.Id).ValueGeneratedNever();
        builder.Property(roomType => roomType.Code).HasMaxLength(RoomType.CodeMaxLength);
        builder.Property(roomType => roomType.Name).HasMaxLength(RoomType.NameMaxLength);
        builder.Property(roomType => roomType.Description).HasMaxLength(RoomType.DescriptionMaxLength);
        builder.Property(roomType => roomType.Amenities);

        builder.HasIndex(roomType => new { roomType.TenantId, roomType.PropertyId, roomType.Code }).IsUnique();
    }
}
