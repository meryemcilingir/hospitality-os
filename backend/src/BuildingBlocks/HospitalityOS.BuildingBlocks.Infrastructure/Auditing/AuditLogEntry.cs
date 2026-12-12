using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Auditing;

/// <summary>
/// One row of <c>audit.audit_logs</c> (security-and-authorization.md §7): who changed what, when, from where. Append-only
/// (the application role may only insert and read), partitioned by month on <see cref="OccurredAt"/>.
/// </summary>
internal sealed class AuditLogEntry
{
    public Guid Id { get; set; }

    public TenantId TenantId { get; set; }

    public PropertyId? PropertyId { get; set; }

    public UserId? UserId { get; set; }

    /// <summary>The platform admin acting on behalf of <see cref="UserId"/> (impersonation, v1.0).</summary>
    public UserId? ImpersonatorId { get; set; }

    /// <summary><c>Created</c>, <c>Updated</c>, <c>Deleted</c> for entities.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>The audited table, schema-qualified (<c>identity.role_assignments</c>).</summary>
    public string EntityType { get; set; } = string.Empty;

    public string EntityId { get; set; } = string.Empty;

    /// <summary>Values before the change (changed properties for updates, all for deletes) as JSON.</summary>
    public string? Before { get; set; }

    /// <summary>Values after the change (changed properties for updates, all for inserts) as JSON.</summary>
    public string? After { get; set; }

    public string? Ip { get; set; }

    public string? UserAgent { get; set; }

    public string? CorrelationId { get; set; }

    public DateTimeOffset OccurredAt { get; set; }
}
