using HospitalityOS.Modules.Reservations.Domain.Rates;
using HospitalityOS.Modules.Reservations.Domain.Reservations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.Reservations.Infrastructure.Configurations;

internal sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable("reservations", table => table.HasCheckConstraint("ck_reservations_departure_after_arrival", "departure > arrival"));
        builder.HasKey(reservation => reservation.Id);
        builder.Property(reservation => reservation.Id).ValueGeneratedNever();
        builder.Property(reservation => reservation.ConfirmationNumber).HasMaxLength(Reservation.ConfirmationNumberLength);
        builder.Property(reservation => reservation.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(reservation => reservation.Source).HasConversion<string>().HasMaxLength(32);
        builder.Property(reservation => reservation.Notes).HasMaxLength(Reservation.NotesMaxLength);
        builder.Property(reservation => reservation.Currency).HasColumnType("char(3)");
        builder.Property(reservation => reservation.RowVersion).IsRowVersion();
        builder.Property(reservation => reservation.CancellationPenalty).HasColumnType("numeric(19,4)");
        builder.Ignore(reservation => reservation.Total);

        // Personal data of the booker (erasure: task 6.3).
        builder.ComplexProperty(reservation => reservation.Booker, booker =>
        {
            booker.Property(value => value.FirstName).HasColumnName("booker_first_name").HasMaxLength(Booker.NameMaxLength);
            booker.Property(value => value.LastName).HasColumnName("booker_last_name").HasMaxLength(Booker.NameMaxLength);
            booker.Property(value => value.Email).HasColumnName("booker_email").HasMaxLength(Booker.EmailMaxLength);
            booker.Property(value => value.Phone).HasColumnName("booker_phone").HasMaxLength(Booker.PhoneMaxLength);
            booker.Property(value => value.Language).HasColumnName("booker_language").HasMaxLength(Booker.LanguageMaxLength);
            booker.Property(value => value.VipLevel).HasColumnName("booker_vip_level");
        });

        builder.HasMany(reservation => reservation.Lines).WithOne().HasForeignKey(line => line.ReservationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(reservation => reservation.Lines).HasField("_lines");

        builder.HasIndex(reservation => new { reservation.TenantId, reservation.ConfirmationNumber }).IsUnique();
        builder.HasIndex(reservation => new { reservation.TenantId, reservation.PropertyId, reservation.Arrival });
    }
}

internal sealed class ReservationLineConfiguration : IEntityTypeConfiguration<ReservationLine>
{
    public void Configure(EntityTypeBuilder<ReservationLine> builder)
    {
        builder.ToTable("reservation_lines", table => table.HasCheckConstraint("ck_reservation_lines_party", "adults >= 1 AND children >= 0"));
        builder.HasKey(line => line.Id);
        builder.Property(line => line.Id).ValueGeneratedNever();
        builder.Property(line => line.RatePlanCode).HasMaxLength(RatePlan.CodeMaxLength);
        builder.Property(line => line.RatePlanName).HasMaxLength(RatePlan.NameMaxLength);
        builder.Property(line => line.MealPlan).HasConversion<string>().HasMaxLength(32);
        builder.Ignore(line => line.Total);

        // R3: the cancellation policy as it was at booking.
        builder.ComplexProperty(line => line.Policy, policy =>
        {
            policy.Property(value => value.Code).HasColumnName("policy_code").HasMaxLength(CancellationPolicy.CodeMaxLength);
            policy.Property(value => value.Name).HasColumnName("policy_name").HasMaxLength(CancellationPolicy.NameMaxLength);
            policy.Property(value => value.FreeUntilHoursBeforeArrival).HasColumnName("policy_free_until_hours_before_arrival");
            policy.Property(value => value.PenaltyType).HasColumnName("policy_penalty_type").HasConversion<string>().HasMaxLength(32);
            policy.Property(value => value.PenaltyValue).HasColumnName("policy_penalty_value").HasColumnType("numeric(19,4)");
        });

        builder.HasMany(line => line.Nights).WithOne().HasForeignKey(night => night.LineId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(line => line.Nights).HasField("_nights");

        builder.HasIndex(line => new { line.TenantId, line.ReservationId });
    }
}

internal sealed class ReservationNightConfiguration : IEntityTypeConfiguration<ReservationNight>
{
    public void Configure(EntityTypeBuilder<ReservationNight> builder)
    {
        builder.ToTable("reservation_nights");
        builder.HasKey(night => new { night.TenantId, night.LineId, night.Date });

        // R3: the price of the night at booking, numeric(19,4) + currency (B4).
        builder.ComplexProperty(night => night.Amount, money =>
        {
            money.Property(value => value.Amount).HasColumnName("amount").HasColumnType("numeric(19,4)");
            money.Property(value => value.Currency).HasColumnName("currency").HasColumnType("char(3)");
        });
    }
}
