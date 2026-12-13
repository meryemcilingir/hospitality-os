using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.PropertySetup.Domain.RoomTypes;

/// <summary>The values of a room type (input of create and update).</summary>
internal sealed record RoomTypeValues(string Code, string Name, int BaseOccupancy, int MaxOccupancy, string? Description, IReadOnlyList<string> Amenities);

/// <summary>
/// A sellable category of rooms (entities.md): inventory, rates and reservations are per room type. The code is unique
/// per property (upper case); <c>1 ≤ BaseOccupancy ≤ MaxOccupancy ≤ 12</c> (MaxOccupancy is checked by R9).
/// </summary>
[Audited]
internal sealed class RoomType
{
    public const int CodeMaxLength = 10;
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 1000;
    public const int MaxGuests = 12;
    public const int MaxAmenities = 30;
    public const int AmenityMaxLength = 50;

    private RoomType(RoomTypeId id, TenantId tenantId, PropertyId propertyId, DateTimeOffset createdAt)
    {
        Id = id;
        TenantId = tenantId;
        PropertyId = propertyId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        Code = string.Empty;
        Name = string.Empty;
        Amenities = [];
    }

    public RoomTypeId Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public int BaseOccupancy { get; private set; }

    public int MaxOccupancy { get; private set; }

    public string? Description { get; private set; }

    public string[] Amenities { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static RoomType Create(TenantId tenantId, PropertyId propertyId, RoomTypeValues values, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var roomType = new RoomType(RoomTypeId.New(clock.UtcNow), tenantId, propertyId, clock.UtcNow);
        roomType.Apply(values);
        return roomType;
    }

    public void Update(RoomTypeValues values, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        Apply(values);
        UpdatedAt = clock.UtcNow;
    }

    public static string NormalizeCode(string code) => SetupText.Require(code, CodeMaxLength).ToUpperInvariant();

    private void Apply(RoomTypeValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.BaseOccupancy < 1 || values.MaxOccupancy > MaxGuests || values.BaseOccupancy > values.MaxOccupancy)
        {
            throw new ArgumentException($"Occupancy must satisfy 1 ≤ base ≤ max ≤ {MaxGuests}.", nameof(values));
        }

        Code = NormalizeCode(values.Code);
        Name = SetupText.Require(values.Name, NameMaxLength);
        BaseOccupancy = values.BaseOccupancy;
        MaxOccupancy = values.MaxOccupancy;
        Description = SetupText.Optional(values.Description, DescriptionMaxLength);
        Amenities = SetupText.List(values.Amenities, MaxAmenities, AmenityMaxLength);
    }
}
