namespace HospitalityOS.BuildingBlocks.Auditing;

/// <summary>
/// Every insert, update and delete of this entity is written to the audit log with before/after values, in the same
/// transaction (security-and-authorization.md §7). Use it for privileged changes: roles, folio reversals,
/// overbooking, out-of-order periods, automation rules.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AuditedAttribute : Attribute;

/// <summary>Keeps a property of an <see cref="AuditedAttribute"/> entity out of the audit log (secrets, hashes).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotAuditedAttribute : Attribute;
