using HospitalityOS.BuildingBlocks.Domain;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Rates;

namespace HospitalityOS.Modules.Reservations.Domain.Reservations;

/// <summary>
/// One room of a reservation (entities.md): room type, rate plan, party, and the snapshot of nightly prices and
/// cancellation policy taken at booking (R3).
/// </summary>
internal sealed class ReservationLine
{
    private readonly List<ReservationNight> _nights = [];

    private ReservationLine()
    {
        RatePlanCode = string.Empty;
        RatePlanName = string.Empty;
        Policy = null!;
    }

    public Guid Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public ReservationId ReservationId { get; private set; }

    public RoomTypeId RoomTypeId { get; private set; }

    public RatePlanId RatePlanId { get; private set; }

    /// <summary>The plan's code at booking (display; the plan may be renamed later).</summary>
    public string RatePlanCode { get; private set; }

    public string RatePlanName { get; private set; }

    public MealPlan MealPlan { get; private set; }

    public int Adults { get; private set; }

    public int Children { get; private set; }

    public CancellationPolicySnapshot Policy { get; private set; }

    /// <summary>The business date the line's stay checked out (set from <c>frontdesk.stay-checked-out</c>).</summary>
    public DateOnly? DepartedOn { get; private set; }

    public IReadOnlyList<ReservationNight> Nights => _nights;

    public Money Total => _nights.Select(night => night.Amount).Aggregate((sum, amount) => sum + amount);

    /// <summary>
    /// R5: the line after a modification — room type, plan and party, and the nights of the new stay. The caller keeps
    /// the snapshot price of every night that remains with the same room type and plan (R3, owner decision 2026-12-13)
    /// and prices only new nights; a changed type or plan re-prices the whole line and takes the plan's current policy.
    /// </summary>
    internal void Change(RoomTypeId roomTypeId, RatePlan plan, CancellationPolicy policy, int adults, int children, StayPrice price, bool keepPolicy)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(price);
        if (adults < 1 || children < 0 || price.Nights.Count == 0)
        {
            throw new ArgumentException("A line has at least one adult and one priced night.", nameof(adults));
        }

        RoomTypeId = roomTypeId;
        RatePlanId = plan.Id;
        RatePlanCode = plan.Code;
        RatePlanName = plan.Name;
        MealPlan = plan.MealPlan;
        Adults = adults;
        Children = children;
        if (!keepPolicy)
        {
            Policy = CancellationPolicySnapshot.Of(policy);
        }

        _nights.Clear();
        _nights.AddRange(price.Nights.Select(night => ReservationNight.Create(TenantId, Id, night.Date, night.Amount)));
    }

    /// <summary>F4: added nights at their price; existing nights keep their snapshot (R3).</summary>
    internal void AddNights(IEnumerable<Rates.NightPrice> nights)
    {
        ArgumentNullException.ThrowIfNull(nights);
        _nights.AddRange(nights.Select(night => ReservationNight.Create(TenantId, Id, night.Date, night.Amount)));
    }

    internal void Depart(DateOnly businessDate) => DepartedOn ??= businessDate;

    /// <summary>The snapshot price of each night (R3).</summary>
    public IReadOnlyDictionary<DateOnly, Money> NightPrices() => _nights.ToDictionary(night => night.Date, night => night.Amount);

    internal static ReservationLine Create(
        TenantId tenantId,
        ReservationId reservationId,
        RoomTypeId roomTypeId,
        RatePlan plan,
        CancellationPolicy policy,
        int adults,
        int children,
        StayPrice price,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(price);
        if (adults < 1 || children < 0 || price.Nights.Count == 0)
        {
            throw new ArgumentException("A line has at least one adult and one priced night.", nameof(adults));
        }

        var line = new ReservationLine
        {
            Id = Guid.CreateVersion7(now),
            TenantId = tenantId,
            ReservationId = reservationId,
            RoomTypeId = roomTypeId,
            RatePlanId = plan.Id,
            RatePlanCode = plan.Code,
            RatePlanName = plan.Name,
            MealPlan = plan.MealPlan,
            Adults = adults,
            Children = children,
            Policy = CancellationPolicySnapshot.Of(policy),
        };
        line._nights.AddRange(price.Nights.Select(night => ReservationNight.Create(tenantId, line.Id, night.Date, night.Amount)));
        return line;
    }
}
