using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.Reservations.Domain.Inventory;

/// <summary>
/// Sellable inventory of one room type on one night (entities.md; data-and-persistence.md §4.1). Rule R1:
/// <c>Sold + Blocked ≤ PhysicalCount − OutOfOrder + OverbookingLimit</c>, enforced by every booking with optimistic
/// concurrency on <c>xmin</c>. Reality can violate it (rooms deactivated, OOO — M1): such rows are reported as conflicts,
/// never silently "fixed". Rows are created for a rolling horizon (<see cref="HorizonDays"/>) by the inventory sync.
/// </summary>
internal sealed class RoomTypeInventory
{
    /// <summary>Nights kept ahead from the property's current date: today … today + 729.</summary>
    public const int HorizonDays = 730;

    private RoomTypeInventory()
    {
    }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public RoomTypeId RoomTypeId { get; private set; }

    public DateOnly Date { get; private set; }

    /// <summary>Active rooms of the type (PropertySetup), followed by the inventory sync.</summary>
    public int PhysicalCount { get; private set; }

    /// <summary>Rooms out of order that night (Maintenance, task 2.3, M1/M5).</summary>
    public int OutOfOrder { get; private set; }

    public int Sold { get; private set; }

    public int Blocked { get; private set; }

    public int OverbookingLimit { get; private set; }

    /// <summary>PostgreSQL <c>xmin</c>: the optimistic concurrency token of R1.</summary>
    public uint RowVersion { get; private set; }

    /// <summary>Rooms still sellable: <c>Physical − OOO + Limit − Sold − Blocked</c> (negative while in conflict).</summary>
    public int Available => PhysicalCount - OutOfOrder + OverbookingLimit - Sold - Blocked;

    /// <summary>Whether <paramref name="rooms"/> more can be sold without breaking R1.</summary>
    public bool CanSell(int rooms) => rooms > 0 && Sold + Blocked + rooms <= PhysicalCount - OutOfOrder + OverbookingLimit;

    /// <summary>Consumes <paramref name="rooms"/> (R1, R2).</summary>
    /// <exception cref="InvalidOperationException">R1 would be broken.</exception>
    public void Sell(int rooms)
    {
        if (!CanSell(rooms))
        {
            throw new InvalidOperationException($"Selling {rooms} would break R1 on {Date:O}.");
        }

        Sold += rooms;
    }

    /// <summary>Gives back <paramref name="rooms"/> (R4, R5, F7); never below zero.</summary>
    public void Release(int rooms)
    {
        if (rooms < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(rooms), "Release at least one room.");
        }

        Sold = Math.Max(0, Sold - rooms);
    }
}
