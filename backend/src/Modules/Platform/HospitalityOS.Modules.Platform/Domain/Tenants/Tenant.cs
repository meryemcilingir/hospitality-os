using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;

namespace HospitalityOS.Modules.Platform.Domain.Tenants;

/// <summary>
/// An organisation and billing unit; owns one or more properties (docs/02-domain/entities.md, Platform). Plan, demo
/// expiry and template source join with the features that use them (demo sandboxes, task 2.9).
/// </summary>
internal sealed class Tenant
{
    public const int NameMaxLength = 200;

    private Tenant(TenantId id, string name, bool isDemo, DateTimeOffset createdAt)
    {
        Id = id;
        Name = name;
        IsDemo = isDemo;
        Status = TenantStatus.Active;
        CreatedAt = createdAt;
    }

    public TenantId Id { get; private set; }

    public string Name { get; private set; }

    public TenantStatus Status { get; private set; }

    public bool IsDemo { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Tenant Create(string name, bool isDemo, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var now = clock.UtcNow;
        return new Tenant(TenantId.New(now), PlatformNames.Require(name, NameMaxLength), isDemo, now);
    }
}
