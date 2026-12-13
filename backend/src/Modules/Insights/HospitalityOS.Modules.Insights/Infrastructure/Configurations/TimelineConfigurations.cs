using HospitalityOS.Modules.Insights.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.Insights.Infrastructure.Configurations;

internal sealed class TimelineEntryConfiguration : IEntityTypeConfiguration<TimelineEntry>
{
    public void Configure(EntityTypeBuilder<TimelineEntry> builder)
    {
        builder.ToTable("timeline_entries");
        builder.HasKey(entry => new { entry.TenantId, entry.PropertyId, entry.Sequence });
        builder.Property(entry => entry.Sequence).ValueGeneratedNever();
        builder.Property(entry => entry.Type).HasMaxLength(100);
        builder.Property(entry => entry.Module).HasMaxLength(32);
        builder.Property(entry => entry.SummaryKey).HasMaxLength(120);
        builder.Property(entry => entry.SummaryArgs).HasColumnType("jsonb");
        builder.Property(entry => entry.ActorType).HasMaxLength(32);
        builder.Property(entry => entry.RoomNumber).HasMaxLength(16);
        builder.Property(entry => entry.CorrelationId).HasMaxLength(100);
        builder.Property(entry => entry.Payload).HasColumnType("jsonb");

        // An event appears once (the inbox already skips redeliveries; this is the final guard).
        builder.HasIndex(entry => new { entry.TenantId, entry.EventId }).IsUnique();
        builder.HasIndex(entry => new { entry.TenantId, entry.PropertyId, entry.OccurredAt });
    }
}

internal sealed class TimelineSequenceConfiguration : IEntityTypeConfiguration<TimelineSequence>
{
    public void Configure(EntityTypeBuilder<TimelineSequence> builder)
    {
        builder.ToTable("timeline_sequences");
        builder.HasKey(row => new { row.TenantId, row.PropertyId });
    }
}
