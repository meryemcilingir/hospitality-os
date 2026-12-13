using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.PropertySetup.Domain.Floors;
using HospitalityOS.Modules.PropertySetup.Domain.Rooms;
using HospitalityOS.Modules.PropertySetup.Domain.RoomTypes;
using HospitalityOS.Modules.PropertySetup.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HospitalityOS.Modules.PropertySetup.Infrastructure;

/// <summary>PropertySetup module persistence, schema <c>property</c> (docs/03-modules/property-setup.md §7).</summary>
internal sealed class PropertySetupDbContext(DbContextOptions<PropertySetupDbContext> options, ITenantContext tenantContext)
    : ModuleDbContext(options, tenantContext)
{
    public const string Schema = "property";

    public DbSet<PropertySettings> Settings => Set<PropertySettings>();

    public DbSet<Floor> Floors => Set<Floor>();

    public DbSet<RoomType> RoomTypes => Set<RoomType>();

    public DbSet<Room> Rooms => Set<Room>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<FloorId>().HaveConversion<FloorIdConverter>();
        configurationBuilder.Properties<RoomTypeId>().HaveConversion<RoomTypeIdConverter>();
        configurationBuilder.Properties<RoomId>().HaveConversion<RoomIdConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PropertySetupDbContext).Assembly);

        // T1, application layer: a caller only ever sees its own tenant. RLS repeats this in the database (T2).
        modelBuilder.Entity<PropertySettings>().HasQueryFilter(settings => settings.TenantId == CurrentTenantId);
        modelBuilder.Entity<Floor>().HasQueryFilter(floor => floor.TenantId == CurrentTenantId);
        modelBuilder.Entity<RoomType>().HasQueryFilter(roomType => roomType.TenantId == CurrentTenantId);
        modelBuilder.Entity<Room>().HasQueryFilter(room => room.TenantId == CurrentTenantId);
    }

    private sealed class FloorIdConverter() : ValueConverter<FloorId, Guid>(id => id.Value, value => new FloorId(value));

    private sealed class RoomTypeIdConverter() : ValueConverter<RoomTypeId, Guid>(id => id.Value, value => new RoomTypeId(value));

    private sealed class RoomIdConverter() : ValueConverter<RoomId, Guid>(id => id.Value, value => new RoomId(value));
}
