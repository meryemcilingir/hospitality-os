using HospitalityOS.BuildingBlocks.Domain;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;

namespace HospitalityOS.Modules.Reservations.Domain.Rates;

/// <summary>
/// The base plan's price of one night of a room type (entities.md: unique rate plan × room type × date). Written in bulk
/// by the rate grid (set-based upsert), read by availability search and booking. Derived plans have none.
/// </summary>
internal sealed class DailyRate
{
    private DailyRate(TenantId tenantId, PropertyId propertyId, RatePlanId ratePlanId, RoomTypeId roomTypeId, DateOnly date, Money amount)
    {
        TenantId = tenantId;
        PropertyId = propertyId;
        RatePlanId = ratePlanId;
        RoomTypeId = roomTypeId;
        Date = date;
        Amount = amount;
    }

    private DailyRate()
    {
        Amount = null!;
    }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public RatePlanId RatePlanId { get; private set; }

    public RoomTypeId RoomTypeId { get; private set; }

    public DateOnly Date { get; private set; }

    public Money Amount { get; private set; }

    public static DailyRate Create(TenantId tenantId, PropertyId propertyId, RatePlanId ratePlanId, RoomTypeId roomTypeId, DateOnly date, Money amount) =>
        amount is { IsNegative: false, IsZero: false }
            ? new DailyRate(tenantId, propertyId, ratePlanId, roomTypeId, date, amount)
            : throw new ArgumentException("A daily rate is greater than zero.", nameof(amount));
}
