using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.PropertySetup.Domain.Floors;

/// <summary>A floor of a property (entities.md). The number is unique per property; rooms belong to one floor.</summary>
[Audited]
internal sealed class Floor
{
    public const int NameMaxLength = 100;
    public const int MinNumber = -5;
    public const int MaxNumber = 200;

    private Floor(FloorId id, TenantId tenantId, PropertyId propertyId, int number, string name, DateTimeOffset createdAt)
    {
        Id = id;
        TenantId = tenantId;
        PropertyId = propertyId;
        Number = number;
        Name = name;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public FloorId Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public int Number { get; private set; }

    public string Name { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Floor Create(TenantId tenantId, PropertyId propertyId, int number, string name, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var now = clock.UtcNow;
        return new Floor(FloorId.New(now), tenantId, propertyId, RequireNumber(number), SetupText.Require(name, NameMaxLength), now);
    }

    /// <returns><see langword="true"/> when the number changed (rooms on this floor report a new floor).</returns>
    public bool Update(int number, string name, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var numberChanged = Number != RequireNumber(number);
        Number = number;
        Name = SetupText.Require(name, NameMaxLength);
        UpdatedAt = clock.UtcNow;
        return numberChanged;
    }

    private static int RequireNumber(int number) =>
        number is >= MinNumber and <= MaxNumber
            ? number
            : throw new ArgumentOutOfRangeException(nameof(number), $"A floor number is between {MinNumber} and {MaxNumber}.");
}
