namespace HospitalityOS.BuildingBlocks.Tenancy;

/// <summary>Identifies a property (hotel) inside a tenant. Property-scoped rows carry it next to <see cref="TenantId"/>.</summary>
public readonly record struct PropertyId(Guid Value)
{
    /// <summary>A new time-ordered (v7) id; the timestamp comes from the injected clock, never from the system time.</summary>
    public static PropertyId New(DateTimeOffset now) => new(Guid.CreateVersion7(now));

    public override string ToString() => Value.ToString();
}
