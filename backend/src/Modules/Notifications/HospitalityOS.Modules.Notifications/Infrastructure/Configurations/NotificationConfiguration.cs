using System.Text.Json;
using HospitalityOS.Modules.Notifications.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.Notifications.Infrastructure.Configurations;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.HasKey(notification => notification.Id);
        builder.Property(notification => notification.Id).ValueGeneratedNever();
        builder.Property(notification => notification.Kind).HasMaxLength(64);
        builder.Property(notification => notification.Severity).HasMaxLength(16);
        builder.Property(notification => notification.Link).HasMaxLength(256);
        // Text parameters of the message (room number, dates, counts), stored as a JSON object.
        builder.Property(notification => notification.Parameters)
            .HasColumnType("jsonb")
            .HasConversion(
                parameters => JsonSerializer.Serialize(parameters, JsonSerializerOptions.Default),
                json => JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonSerializerOptions.Default) ?? new Dictionary<string, string>(),
                new ValueComparer<Dictionary<string, string>>(
                    (left, right) => left!.Count == right!.Count && !left.Except(right).Any(),
                    parameters => parameters.Aggregate(0, (hash, pair) => HashCode.Combine(hash, pair.Key, pair.Value)),
                    parameters => new Dictionary<string, string>(parameters)));

        // The panel: a user's latest notifications in one property.
        builder.HasIndex(notification => new { notification.TenantId, notification.PropertyId, notification.RecipientId, notification.CreatedAt });

        // One notification per source event and recipient (a second consumer run must not duplicate it).
        builder.HasIndex(notification => new { notification.TenantId, notification.SourceEventId, notification.RecipientId }).IsUnique();
    }
}
