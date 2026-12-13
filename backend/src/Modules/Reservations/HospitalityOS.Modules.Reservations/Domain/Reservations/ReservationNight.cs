using HospitalityOS.BuildingBlocks.Domain;
using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Reservations.Domain.Reservations;

/// <summary>The price of one night of a line, snapshotted at booking (R3). Room charges (night audit, 1.12) post it.</summary>
internal sealed class ReservationNight
{
    private ReservationNight()
    {
        Amount = null!;
    }

    private ReservationNight(TenantId tenantId, Guid lineId, DateOnly date, Money amount)
    {
        TenantId = tenantId;
        LineId = lineId;
        Date = date;
        Amount = amount;
    }

    public TenantId TenantId { get; private set; }

    public Guid LineId { get; private set; }

    public DateOnly Date { get; private set; }

    public Money Amount { get; private set; }

    internal static ReservationNight Create(TenantId tenantId, Guid lineId, DateOnly date, Money amount) => new(tenantId, lineId, date, amount);
}
