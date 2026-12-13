using System.Security.Cryptography;
using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.PropertySetup.Domain.Rooms;

/// <summary>
/// A physical room (entities.md). The number is unique per property. Rooms are never deleted, only deactivated
/// (data-and-persistence.md §2: soft delete for configuration entities); only active rooms count as physical inventory.
/// </summary>
[Audited]
internal sealed class Room
{
    public const int NumberMaxLength = 10;
    public const int MaxFeatures = 30;
    public const int FeatureMaxLength = 50;

    /// <summary>Length of <see cref="StaticQrCode"/>: 16 random bytes as base64url.</summary>
    public const int StaticQrCodeLength = 22;

    private Room(RoomId id, TenantId tenantId, PropertyId propertyId, string staticQrCode, DateTimeOffset createdAt)
    {
        Id = id;
        TenantId = tenantId;
        PropertyId = propertyId;
        StaticQrCode = staticQrCode;
        IsActive = true;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        Number = string.Empty;
        Features = [];
    }

    public RoomId Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public string Number { get; private set; }

    public FloorId FloorId { get; private set; }

    public RoomTypeId RoomTypeId { get; private set; }

    public string[] Features { get; private set; }

    /// <summary>
    /// Unguessable code printed as the in-room QR (G2 path b). It identifies the room, never a stay: the guest app
    /// resolves the room's current stay and asks for verification (task 3.1).
    /// </summary>
    public string StaticQrCode { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Room Create(
        TenantId tenantId,
        PropertyId propertyId,
        string number,
        FloorId floorId,
        RoomTypeId roomTypeId,
        IEnumerable<string>? features,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var room = new Room(RoomId.New(clock.UtcNow), tenantId, propertyId, NewQrCode(), clock.UtcNow);
        room.Apply(number, floorId, roomTypeId, features);
        return room;
    }

    /// <returns>The previous room type when it changed, else <see langword="null"/>.</returns>
    public RoomTypeId? Update(string number, FloorId floorId, RoomTypeId roomTypeId, IEnumerable<string>? features, bool isActive, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var previousType = RoomTypeId;
        Apply(number, floorId, roomTypeId, features);
        IsActive = isActive;
        UpdatedAt = clock.UtcNow;
        return previousType == roomTypeId ? null : previousType;
    }

    /// <returns><see langword="true"/> when the room was active.</returns>
    public bool Deactivate(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (!IsActive)
        {
            return false;
        }

        IsActive = false;
        UpdatedAt = clock.UtcNow;
        return true;
    }

    public static string NormalizeNumber(string number) => SetupText.Require(number, NumberMaxLength).ToUpperInvariant();

    private void Apply(string number, FloorId floorId, RoomTypeId roomTypeId, IEnumerable<string>? features)
    {
        if (floorId.Value == Guid.Empty || roomTypeId.Value == Guid.Empty)
        {
            throw new ArgumentException("A room has a floor and a room type.", nameof(floorId));
        }

        Number = NormalizeNumber(number);
        FloorId = floorId;
        RoomTypeId = roomTypeId;
        Features = SetupText.List(features, MaxFeatures, FeatureMaxLength);
    }

    private static string NewQrCode() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(16)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
