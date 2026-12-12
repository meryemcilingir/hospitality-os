using HospitalityOS.Modules.Identity.Domain.Roles;
using HospitalityOS.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalityOS.Modules.Identity.Infrastructure.Configurations;

internal sealed class RoleAssignmentConfiguration : IEntityTypeConfiguration<RoleAssignment>
{
    public void Configure(EntityTypeBuilder<RoleAssignment> builder)
    {
        builder.ToTable("role_assignments", table => table.HasCheckConstraint(
            "ck_role_assignments_organization_scope_is_tenant",
            "scope_type <> 'Organization' OR scope_id = tenant_id"));
        builder.HasKey(assignment => assignment.Id);
        builder.Property(assignment => assignment.Id).ValueGeneratedNever();
        builder.Property(assignment => assignment.RoleCode).HasMaxLength(RoleAssignment.RoleCodeMaxLength);
        builder.Property(assignment => assignment.ScopeType).HasConversion<string>().HasMaxLength(32);

        builder.HasOne<User>().WithMany().HasForeignKey(assignment => assignment.UserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(assignment => new { assignment.TenantId, assignment.UserId, assignment.RoleCode, assignment.ScopeType, assignment.ScopeId })
            .IsUnique();
        builder.HasIndex(assignment => assignment.UserId);
    }
}
