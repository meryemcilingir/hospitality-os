using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.FrontDesk.Domain.NightAudit;

/// <summary>
/// F9 step 3 made idempotent in FrontDesk: one row per (stay, business date) whose room charge was emitted, written with
/// the <c>room-charge-due</c> event in one transaction. Billing's unique source (B3) is the second guard.
/// </summary>
internal sealed class RoomChargeMarker
{
    private RoomChargeMarker()
    {
        Currency = string.Empty;
    }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public Guid StayId { get; private set; }

    public DateOnly BusinessDate { get; private set; }

    public Guid RunId { get; private set; }

    public decimal Amount { get; private set; }

    public string Currency { get; private set; }

    public static RoomChargeMarker Create(TenantId tenantId, PropertyId propertyId, Guid stayId, DateOnly businessDate, Guid runId, decimal amount, string currency) =>
        new() { TenantId = tenantId, PropertyId = propertyId, StayId = stayId, BusinessDate = businessDate, RunId = runId, Amount = amount, Currency = currency };
}

/// <summary>F9 step 4: the figures of an audited business date (input of the KPIs, task 5.6).</summary>
internal sealed class DailyFigures
{
    private DailyFigures()
    {
        Currency = string.Empty;
    }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public DateOnly BusinessDate { get; private set; }

    public int RoomsOccupied { get; private set; }

    public int Arrivals { get; private set; }

    public int Departures { get; private set; }

    public int NoShows { get; private set; }

    public int RoomCharges { get; private set; }

    public decimal RoomRevenue { get; private set; }

    public string Currency { get; private set; }

    public DateTimeOffset CapturedAt { get; private set; }

    public static DailyFigures Capture(
        TenantId tenantId,
        PropertyId propertyId,
        DateOnly businessDate,
        int roomsOccupied,
        int arrivals,
        int departures,
        int noShows,
        int roomCharges,
        decimal roomRevenue,
        string currency,
        DateTimeOffset now) =>
        new()
        {
            TenantId = tenantId,
            PropertyId = propertyId,
            BusinessDate = businessDate,
            RoomsOccupied = roomsOccupied,
            Arrivals = arrivals,
            Departures = departures,
            NoShows = noShows,
            RoomCharges = roomCharges,
            RoomRevenue = roomRevenue,
            Currency = currency,
            CapturedAt = now,
        };
}
