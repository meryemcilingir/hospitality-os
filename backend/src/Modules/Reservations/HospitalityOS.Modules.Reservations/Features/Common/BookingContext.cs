using HospitalityOS.BuildingBlocks.Domain;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Rates;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Features.Common;

/// <summary>
/// What booking and modification need of the property for a stay: room types, sellable plans with their policies and
/// the base plan's daily rates of the nights. Lines are priced with <see cref="StayPricing"/> — the same code the
/// availability search uses.
/// </summary>
internal sealed class BookingContext
{
    private BookingContext(
        PropertyScope scope,
        IReadOnlyDictionary<Guid, RoomTypeInfo> roomTypes,
        IReadOnlyDictionary<Guid, RatePlan> plans,
        IReadOnlyDictionary<Guid, CancellationPolicy> policies,
        IReadOnlyDictionary<(RoomTypeId, DateOnly), Money> baseRates)
    {
        Scope = scope;
        RoomTypes = roomTypes;
        Plans = plans;
        Policies = policies;
        BaseRates = baseRates;
    }

    public PropertyScope Scope { get; }

    public IReadOnlyDictionary<Guid, RoomTypeInfo> RoomTypes { get; }

    /// <summary>Sellable plans only (active; derived with an active base).</summary>
    public IReadOnlyDictionary<Guid, RatePlan> Plans { get; }

    public IReadOnlyDictionary<Guid, CancellationPolicy> Policies { get; }

    public IReadOnlyDictionary<(RoomTypeId, DateOnly), Money> BaseRates { get; }

    public static async Task<BookingContext> LoadAsync(ReservationsDbContext db, IPropertySetupApi setup, PropertyScope scope, DateOnly from, DateOnly until, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(scope);
        var roomTypes = (await setup.GetRoomTypesAsync(scope.PropertyId, cancellationToken)).ToDictionary(type => type.Id.Value);
        var plans = StayPricing.Sellable(await db.RatePlans.AsNoTracking().Where(plan => plan.PropertyId == scope.PropertyId).ToListAsync(cancellationToken))
            .ToDictionary(plan => plan.Id.Value);
        var policies = await db.CancellationPolicies.AsNoTracking()
            .Where(policy => policy.PropertyId == scope.PropertyId)
            .ToDictionaryAsync(policy => policy.Id, cancellationToken);
        var rates = await db.DailyRates.AsNoTracking()
            .Where(rate => rate.PropertyId == scope.PropertyId && rate.Date >= from && rate.Date < until)
            .Join(db.RatePlans.Where(plan => !plan.IsDerived), rate => rate.RatePlanId, plan => plan.Id, (rate, _) => rate)
            .ToListAsync(cancellationToken);
        return new BookingContext(scope, roomTypes, plans, policies, rates.ToDictionary(rate => (rate.RoomTypeId, rate.Date), rate => rate.Amount));
    }

    /// <summary>
    /// The room type (404), R9 (422 <c>occupancy_exceeded</c>) and the sellable plan (422 <c>rate_plan_not_sellable</c>) of a line.
    /// </summary>
    public Result<(RoomTypeInfo Type, RatePlan Plan)> Check(Guid roomTypeId, Guid ratePlanId, int adults, int children)
    {
        if (!RoomTypes.TryGetValue(roomTypeId, out var type))
        {
            return ReservationsErrors.RoomTypeNotFound;
        }

        if (adults + children > type.MaxOccupancy)
        {
            return ReservationsErrors.OccupancyExceeded;
        }

        return Plans.TryGetValue(ratePlanId, out var plan) ? (type, plan) : ReservationsErrors.RatePlanNotSellable;
    }

    /// <summary>
    /// Prices the nights of a line; <paramref name="kept"/> nights keep their snapshot price (R3, R10). 422
    /// <c>rate_not_available</c> when a new night has no base rate, <c>currency_mismatch</c> outside the property currency.
    /// </summary>
    public Result<StayPrice> Price(RatePlan plan, RoomTypeId roomType, IReadOnlyList<DateOnly> nights, IReadOnlyDictionary<DateOnly, Money>? kept = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(nights);
        var newNights = nights.Where(night => kept is null || !kept.ContainsKey(night)).ToList();
        var priced = newNights.Count == 0 ? new StayPrice([]) : StayPricing.Price(plan, roomType, newNights, BaseRates);
        if (priced is null)
        {
            return ReservationsErrors.RateNotAvailable;
        }

        var byNight = priced.Nights.ToDictionary(night => night.Date, night => night.Amount);
        var all = nights.Select(night => new NightPrice(night, kept is not null && kept.TryGetValue(night, out var amount) ? amount : byNight[night])).ToList();
        return all.Any(night => night.Amount.Currency != Scope.Settings.Currency) ? ReservationsErrors.CurrencyMismatch : new StayPrice(all);
    }
}
