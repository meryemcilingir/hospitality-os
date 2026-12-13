using HospitalityOS.Modules.Billing.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.Billing.Infrastructure.Configurations;

internal sealed class FolioConfiguration : IEntityTypeConfiguration<Folio>
{
    public void Configure(EntityTypeBuilder<Folio> builder)
    {
        builder.ToTable("folios");
        builder.HasKey(folio => folio.Id);
        builder.Property(folio => folio.Id).ValueGeneratedNever();
        builder.Property(folio => folio.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(folio => folio.Currency).HasColumnType("char(3)");
        builder.Property(folio => folio.Balance).HasColumnType("numeric(19,4)");
        builder.Property(folio => folio.RowVersion).IsRowVersion();
        builder.Ignore(folio => folio.IsOpen);

        // One folio per stay (v1, entities.md).
        builder.HasIndex(folio => new { folio.TenantId, folio.StayId }).IsUnique();
    }
}

internal sealed class FolioEntryConfiguration : IEntityTypeConfiguration<FolioEntry>
{
    public void Configure(EntityTypeBuilder<FolioEntry> builder)
    {
        builder.ToTable("folio_entries", table =>
        {
            table.HasCheckConstraint("ck_folio_entries_amount_positive", "amount > 0");
            table.HasCheckConstraint("ck_folio_entries_reversal", "(type = 'Reversal') = (reverses_entry_id IS NOT NULL AND reversed_type IS NOT NULL)");
        });
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).ValueGeneratedNever();
        builder.Property(entry => entry.Type).HasConversion<string>().HasMaxLength(32);
        builder.Property(entry => entry.ReversedType).HasConversion<string>().HasMaxLength(32);
        builder.Property(entry => entry.Category).HasConversion<string>().HasMaxLength(32);
        builder.Property(entry => entry.PaymentMethod).HasConversion<string>().HasMaxLength(32);
        builder.Property(entry => entry.Description).HasMaxLength(FolioEntry.DescriptionMaxLength);
        builder.Property(entry => entry.PaymentReference).HasMaxLength(FolioEntry.ReferenceMaxLength);
        builder.Property(entry => entry.SourceType).HasMaxLength(FolioEntry.SourceMaxLength);
        builder.Property(entry => entry.SourceId).HasMaxLength(FolioEntry.SourceMaxLength);
        builder.Ignore(entry => entry.SignedAmount);
        builder.ComplexProperty(entry => entry.Amount, money =>
        {
            money.Property(value => value.Amount).HasColumnName("amount").HasColumnType("numeric(19,4)");
            money.Property(value => value.Currency).HasColumnName("currency").HasColumnType("char(3)");
        });

        builder.HasOne<Folio>().WithMany().HasForeignKey(entry => entry.FolioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entry => new { entry.TenantId, entry.FolioId });

        // B3: each source posts at most once (room charge source = stay + business date).
        builder.HasIndex(entry => new { entry.TenantId, entry.SourceType, entry.SourceId })
            .IsUnique()
            .HasFilter("source_type IS NOT NULL")
            .HasDatabaseName("ux_folio_entries_source");

        // B1: an entry is reversed at most once.
        builder.HasIndex(entry => new { entry.TenantId, entry.ReversesEntryId })
            .IsUnique()
            .HasFilter("reverses_entry_id IS NOT NULL")
            .HasDatabaseName("ux_folio_entries_reversed_once");
    }
}
