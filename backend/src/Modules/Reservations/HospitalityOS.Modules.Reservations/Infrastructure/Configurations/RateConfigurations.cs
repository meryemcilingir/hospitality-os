using HospitalityOS.Modules.Reservations.Domain.Rates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.Reservations.Infrastructure.Configurations;

internal sealed class CancellationPolicyConfiguration : IEntityTypeConfiguration<CancellationPolicy>
{
    public void Configure(EntityTypeBuilder<CancellationPolicy> builder)
    {
        builder.ToTable("cancellation_policies");
        builder.HasKey(policy => policy.Id);
        builder.Property(policy => policy.Id).ValueGeneratedNever();
        builder.Property(policy => policy.Code).HasMaxLength(CancellationPolicy.CodeMaxLength);
        builder.Property(policy => policy.Name).HasMaxLength(CancellationPolicy.NameMaxLength);
        builder.Property(policy => policy.PenaltyType).HasConversion<string>().HasMaxLength(32);
        builder.Property(policy => policy.PenaltyValue).HasColumnType("numeric(19,4)");

        builder.HasIndex(policy => new { policy.TenantId, policy.PropertyId, policy.Code }).IsUnique();
    }
}

internal sealed class RatePlanConfiguration : IEntityTypeConfiguration<RatePlan>
{
    public void Configure(EntityTypeBuilder<RatePlan> builder)
    {
        builder.ToTable("rate_plans", table => table.HasCheckConstraint(
            "ck_rate_plans_derivation",
            "(is_derived AND parent_rate_plan_id IS NOT NULL AND derivation IS NOT NULL AND derivation_value > 0 AND derivation_value < 100)"
            + " OR (NOT is_derived AND parent_rate_plan_id IS NULL AND derivation IS NULL AND derivation_value IS NULL)"));
        builder.HasKey(plan => plan.Id);
        builder.Property(plan => plan.Id).ValueGeneratedNever();
        builder.Property(plan => plan.Code).HasMaxLength(RatePlan.CodeMaxLength);
        builder.Property(plan => plan.Name).HasMaxLength(RatePlan.NameMaxLength);
        builder.Property(plan => plan.MealPlan).HasConversion<string>().HasMaxLength(32);
        builder.Property(plan => plan.Derivation).HasConversion<string>().HasMaxLength(32);
        builder.Property(plan => plan.DerivationValue).HasColumnType("numeric(5,2)");

        builder.HasOne<CancellationPolicy>().WithMany().HasForeignKey(plan => plan.CancellationPolicyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RatePlan>().WithMany().HasForeignKey(plan => plan.ParentRatePlanId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(plan => new { plan.TenantId, plan.PropertyId, plan.Code }).IsUnique();

        // v0.1: one base plan (BAR) per property; the final guard under concurrent creation.
        builder.HasIndex(plan => new { plan.TenantId, plan.PropertyId })
            .IsUnique()
            .HasFilter("NOT is_derived")
            .HasDatabaseName("ux_rate_plans_one_base_plan_per_property");
    }
}

internal sealed class DailyRateConfiguration : IEntityTypeConfiguration<DailyRate>
{
    public void Configure(EntityTypeBuilder<DailyRate> builder)
    {
        builder.ToTable("daily_rates", table => table.HasCheckConstraint("ck_daily_rates_amount_positive", "amount > 0"));
        builder.HasKey(rate => new { rate.TenantId, rate.RatePlanId, rate.RoomTypeId, rate.Date });
        builder.ComplexProperty(rate => rate.Amount, money =>
        {
            money.Property(value => value.Amount).HasColumnName("amount").HasColumnType("numeric(19,4)");
            money.Property(value => value.Currency).HasColumnName("currency").HasColumnType("char(3)");
        });

        builder.HasOne<RatePlan>().WithMany().HasForeignKey(rate => rate.RatePlanId).OnDelete(DeleteBehavior.Cascade);

        // Availability search reads every room type of a property for a date range.
        builder.HasIndex(rate => new { rate.TenantId, rate.PropertyId, rate.Date });
    }
}
