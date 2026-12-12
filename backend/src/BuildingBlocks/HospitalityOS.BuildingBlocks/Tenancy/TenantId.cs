namespace HospitalityOS.BuildingBlocks.Tenancy;

/// <summary>Identifies a tenant (organisation, billing unit). Every tenant-scoped row carries it (T1).</summary>
public readonly record struct TenantId(Guid Value)
{
    /// <summary>A new time-ordered (v7) id; the timestamp comes from the injected clock, never from the system time.</summary>
    public static TenantId New(DateTimeOffset now) => new(Guid.CreateVersion7(now));

    public override string ToString() => Value.ToString();
}
