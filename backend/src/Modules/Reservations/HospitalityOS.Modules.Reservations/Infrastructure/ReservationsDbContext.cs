using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Assignments;
using HospitalityOS.Modules.Reservations.Domain.BusinessDates;
using HospitalityOS.Modules.Reservations.Domain.Inventory;
using HospitalityOS.Modules.Reservations.Domain.Rates;
using HospitalityOS.Modules.Reservations.Domain.Reservations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HospitalityOS.Modules.Reservations.Infrastructure;

/// <summary>Reservations module persistence, schema <c>reservations</c> (docs/03-modules/reservations.md §7).</summary>
internal sealed class ReservationsDbContext(DbContextOptions<ReservationsDbContext> options, ITenantContext tenantContext)
    : ModuleDbContext(options, tenantContext)
{
    public const string Schema = "reservations";

    public DbSet<CancellationPolicy> CancellationPolicies => Set<CancellationPolicy>();

    public DbSet<RatePlan> RatePlans => Set<RatePlan>();

    public DbSet<DailyRate> DailyRates => Set<DailyRate>();

    public DbSet<RoomTypeInventory> Inventory => Set<RoomTypeInventory>();

    public DbSet<Reservation> Reservations => Set<Reservation>();

    public DbSet<RoomAssignment> Assignments => Set<RoomAssignment>();

    public DbSet<BusinessDateCopy> BusinessDates => Set<BusinessDateCopy>();

    public DbSet<Domain.Blocks.RoomBlock> RoomBlocks => Set<Domain.Blocks.RoomBlock>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<RoomTypeId>().HaveConversion<RoomTypeIdConverter>();
        configurationBuilder.Properties<RoomId>().HaveConversion<RoomIdConverter>();
        configurationBuilder.Properties<RatePlanId>().HaveConversion<RatePlanIdConverter>();
        configurationBuilder.Properties<ReservationId>().HaveConversion<ReservationIdConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ReservationsDbContext).Assembly);

        // T1, application layer: a caller only ever sees its own tenant. RLS repeats this in the database (T2).
        modelBuilder.Entity<CancellationPolicy>().HasQueryFilter(policy => policy.TenantId == CurrentTenantId);
        modelBuilder.Entity<RatePlan>().HasQueryFilter(plan => plan.TenantId == CurrentTenantId);
        modelBuilder.Entity<DailyRate>().HasQueryFilter(rate => rate.TenantId == CurrentTenantId);
        modelBuilder.Entity<RoomTypeInventory>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
        modelBuilder.Entity<Reservation>().HasQueryFilter(reservation => reservation.TenantId == CurrentTenantId);
        modelBuilder.Entity<ReservationLine>().HasQueryFilter(line => line.TenantId == CurrentTenantId);
        modelBuilder.Entity<ReservationNight>().HasQueryFilter(night => night.TenantId == CurrentTenantId);
        modelBuilder.Entity<RoomAssignment>().HasQueryFilter(assignment => assignment.TenantId == CurrentTenantId);
        modelBuilder.Entity<BusinessDateCopy>().HasQueryFilter(copy => copy.TenantId == CurrentTenantId);
        modelBuilder.Entity<Domain.Blocks.RoomBlock>().HasQueryFilter(block => block.TenantId == CurrentTenantId);
        modelBuilder.Entity<BusinessDateCopy>(builder =>
        {
            builder.ToTable("business_dates");
            builder.HasKey(copy => copy.PropertyId);
            builder.Property(copy => copy.PropertyId).ValueGeneratedNever();
            builder.HasIndex(copy => new { copy.TenantId, copy.PropertyId }).IsUnique();
        });
    }

    private sealed class RoomTypeIdConverter() : ValueConverter<RoomTypeId, Guid>(id => id.Value, value => new RoomTypeId(value));

    private sealed class RoomIdConverter() : ValueConverter<RoomId, Guid>(id => id.Value, value => new RoomId(value));

    private sealed class RatePlanIdConverter() : ValueConverter<RatePlanId, Guid>(id => id.Value, value => new RatePlanId(value));

    private sealed class ReservationIdConverter() : ValueConverter<ReservationId, Guid>(id => id.Value, value => new ReservationId(value));
}
