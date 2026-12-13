using HospitalityOS.Modules.PropertySetup.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.PropertySetup.Infrastructure.Configurations;

internal sealed class PropertySettingsConfiguration : IEntityTypeConfiguration<PropertySettings>
{
    public void Configure(EntityTypeBuilder<PropertySettings> builder)
    {
        builder.ToTable("property_settings");
        builder.HasKey(settings => settings.PropertyId);
        builder.Property(settings => settings.PropertyId).ValueGeneratedNever();
        builder.Property(settings => settings.TimeZoneId).HasMaxLength(64);
        builder.Property(settings => settings.Currency).HasColumnType("char(3)");
        builder.Property(settings => settings.DefaultLanguage).HasMaxLength(PropertySettings.LanguageMaxLength);
        builder.Property(settings => settings.Languages);

        // Money as a complex type: numeric(19,4) + char(3) (data-and-persistence.md §2).
        builder.ComplexProperty(settings => settings.ReversalLimit, money =>
        {
            money.Property(value => value.Amount).HasColumnName("reversal_limit_amount").HasColumnType("numeric(19,4)");
            money.Property(value => value.Currency).HasColumnName("reversal_limit_currency").HasColumnType("char(3)");
        });

        builder.HasIndex(settings => new { settings.TenantId, settings.PropertyId }).IsUnique();
    }
}
