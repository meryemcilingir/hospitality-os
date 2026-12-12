namespace HospitalityOS.BuildingBlocks.Security;

/// <summary>Identifies a staff user. Users are global (one login, memberships in several tenants, ADR-0013).</summary>
public readonly record struct UserId(Guid Value)
{
    /// <summary>A new time-ordered (v7) id; the timestamp comes from the injected clock, never from the system time.</summary>
    public static UserId New(DateTimeOffset now) => new(Guid.CreateVersion7(now));

    public override string ToString() => Value.ToString();
}
