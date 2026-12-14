using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.PropertySetup.Contracts;

/// <summary>
/// Synchronous queries of the property structure for other modules (modules.md §3: Reservations, Billing, FrontDesk,
/// Housekeeping, Maintenance → PropertySetup). Runs inside the caller's unit of work and tenant context, so it only
/// ever sees the current tenant's properties (T1, T2).
/// </summary>
public interface IPropertySetupApi
{
    /// <summary>The property's settings, or <see langword="null"/> when the property has not been configured yet.</summary>
    Task<PropertySettingsInfo?> GetSettingsAsync(PropertyId propertyId, CancellationToken cancellationToken);

    /// <summary>The property's room types with the number of active rooms of each, ordered by code.</summary>
    Task<IReadOnlyList<RoomTypeInfo>> GetRoomTypesAsync(PropertyId propertyId, CancellationToken cancellationToken);

    /// <summary>The property's rooms (active and inactive) with floor and room type, ordered by floor and number.</summary>
    Task<IReadOnlyList<RoomInfo>> GetRoomsAsync(PropertyId propertyId, CancellationToken cancellationToken);
}

/// <summary>A physical room as other modules see it (assignment, occupancy, boards).</summary>
public sealed record RoomInfo(RoomId Id, string Number, int Floor, RoomTypeId RoomTypeId, bool IsActive);

/// <summary>What other modules need of the property settings: time zone, currency and the check-in/out policy.</summary>
/// <remarks><c>TimeZoneId</c>: IANA time zone, e.g. <c>Europe/Istanbul</c>.</remarks>
/// <remarks><c>Currency</c>: ISO 4217 code; every amount of the property uses it (rule B4).</remarks>
/// <remarks><c>InspectionRequired</c>: cleaned rooms wait for a supervisor's inspection (H2, Housekeeping, task 2.1).</remarks>
public sealed record PropertySettingsInfo(
    PropertyId PropertyId,
    string TimeZoneId,
    string Currency,
    TimeOnly CheckInTime,
    TimeOnly CheckOutTime,
    decimal ReversalLimit = 0m,
    bool InspectionRequired = false,
    int OosWarningDays = 7)
{
    /// <summary>The property's local calendar date at <paramref name="utcNow"/>.</summary>
    public DateOnly LocalDate(DateTimeOffset utcNow) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId)).DateTime);
}

/// <summary>A room type and the number of its active rooms (the physical count of the inventory, task 1.3).</summary>
public sealed record RoomTypeInfo(
    RoomTypeId Id,
    string Code,
    string Name,
    int BaseOccupancy,
    int MaxOccupancy,
    int ActiveRoomCount);
