using HospitalityOS.Modules.FrontDesk.Domain.NightAudit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.FrontDesk.Infrastructure.Configurations;

internal sealed class NightAuditRunConfiguration : IEntityTypeConfiguration<NightAuditRun>
{
    public void Configure(EntityTypeBuilder<NightAuditRun> builder)
    {
        builder.ToTable("night_audit_runs");
        builder.HasKey(run => run.Id);
        builder.Property(run => run.Id).ValueGeneratedNever();
        builder.Property(run => run.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(run => run.LastError).HasMaxLength(NightAuditRun.ErrorMaxLength);
        builder.HasMany(run => run.Steps).WithOne().HasForeignKey(step => step.RunId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(run => run.Steps).HasField("_steps");

        // One audit per business date (F8, F9: a date is audited once; a failed run is resumed, not restarted).
        builder.HasIndex(run => new { run.TenantId, run.PropertyId, run.BusinessDate }).IsUnique();
    }
}

internal sealed class NightAuditStepConfiguration : IEntityTypeConfiguration<NightAuditStep>
{
    public void Configure(EntityTypeBuilder<NightAuditStep> builder)
    {
        builder.ToTable("night_audit_steps");
        builder.HasKey(step => new { step.TenantId, step.RunId, step.Number });
        builder.Property(step => step.Name).HasMaxLength(64);
        builder.Property(step => step.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(step => step.Result).HasMaxLength(NightAuditRun.ErrorMaxLength);
    }
}

internal sealed class RoomChargeMarkerConfiguration : IEntityTypeConfiguration<RoomChargeMarker>
{
    public void Configure(EntityTypeBuilder<RoomChargeMarker> builder)
    {
        builder.ToTable("room_charges_emitted");
        builder.HasKey(marker => new { marker.TenantId, marker.StayId, marker.BusinessDate });
        builder.Property(marker => marker.Amount).HasColumnType("numeric(19,4)");
        builder.Property(marker => marker.Currency).HasColumnType("char(3)");
        builder.HasIndex(marker => new { marker.TenantId, marker.PropertyId, marker.BusinessDate });
    }
}

internal sealed class DailyFiguresConfiguration : IEntityTypeConfiguration<DailyFigures>
{
    public void Configure(EntityTypeBuilder<DailyFigures> builder)
    {
        builder.ToTable("daily_figures");
        builder.HasKey(figures => new { figures.TenantId, figures.PropertyId, figures.BusinessDate });
        builder.Property(figures => figures.RoomRevenue).HasColumnType("numeric(19,4)");
        builder.Property(figures => figures.Currency).HasColumnType("char(3)");
    }
}
