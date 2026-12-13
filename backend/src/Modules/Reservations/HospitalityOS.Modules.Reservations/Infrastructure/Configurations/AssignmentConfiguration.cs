using HospitalityOS.Modules.Reservations.Domain.Assignments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.Reservations.Infrastructure.Configurations;

internal sealed class AssignmentConfiguration : IEntityTypeConfiguration<RoomAssignment>
{
    /// <summary>R6's final guard, created by the migration (EF cannot model exclusion constraints).</summary>
    public const string ExclusionConstraint = "ex_room_assignments_no_overlap";

    public void Configure(EntityTypeBuilder<RoomAssignment> builder)
    {
        builder.ToTable("room_assignments", table => table.HasCheckConstraint("ck_room_assignments_period", "to_date > from_date"));
        builder.HasKey(assignment => assignment.Id);
        builder.Property(assignment => assignment.Id).ValueGeneratedNever();
        builder.Property(assignment => assignment.From).HasColumnName("from_date");
        builder.Property(assignment => assignment.To).HasColumnName("to_date");
        builder.Property(assignment => assignment.Status).HasConversion<string>().HasMaxLength(32);

        builder.HasIndex(assignment => new { assignment.TenantId, assignment.LineId });
        builder.HasIndex(assignment => new { assignment.TenantId, assignment.PropertyId, assignment.RoomId });
    }
}
