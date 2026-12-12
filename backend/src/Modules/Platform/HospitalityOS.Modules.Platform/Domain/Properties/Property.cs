using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;

namespace HospitalityOS.Modules.Platform.Domain.Properties;

/// <summary>Registry entry of a hotel inside a tenant (docs/02-domain/entities.md, Platform). Tenant-scoped row (T1, T2).</summary>
internal sealed class Property
{
    public const int NameMaxLength = 200;

    private Property(PropertyId id, TenantId tenantId, string name, DateTimeOffset createdAt)
    {
        Id = id;
        TenantId = tenantId;
        Name = name;
        Status = PropertyStatus.Active;
        CreatedAt = createdAt;
    }

    public PropertyId Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public string Name { get; private set; }

    public PropertyStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Property Create(TenantId tenantId, string name, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (tenantId.Value == Guid.Empty)
        {
            throw new ArgumentException("A property belongs to a tenant.", nameof(tenantId));
        }

        var now = clock.UtcNow;
        return new Property(PropertyId.New(now), tenantId, PlatformNames.Require(name, NameMaxLength), now);
    }
}
