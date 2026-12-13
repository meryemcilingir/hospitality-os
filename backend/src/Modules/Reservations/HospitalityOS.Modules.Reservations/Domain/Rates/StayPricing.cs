using HospitalityOS.BuildingBlocks.Domain;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.Reservations.Domain.Rates;

/// <summary>The price of every night of a stay under one rate plan.</summary>
internal sealed record StayPrice(IReadOnlyList<NightPrice> Nights)
{
    public Money Total => Nights.Select(night => night.Amount).Aggregate((sum, amount) => sum + amount);

    /// <summary>Rooms per (room type, night) of lines: every line is one room on each of its nights (R2).</summary>
    public static Dictionary<(PropertySetup.Contracts.RoomTypeId RoomType, DateOnly Night), int> Demand(IEnumerable<(PropertySetup.Contracts.RoomTypeId Type, IEnumerable<DateOnly> Nights)> lines) =>
        lines.SelectMany(line => line.Nights.Select(night => (line.Type, night)))
            .GroupBy(key => key)
            .ToDictionary(group => group.Key, group => group.Count());
}

/// <summary>The price of one night.</summary>
internal sealed record NightPrice(DateOnly Date, Money Amount);

/// <summary>
/// Prices a stay (R2: the nights <c>[arrival, departure)</c>) from the base plan's daily rates. Shared by availability
/// search (1.4) and booking (1.5), so the guest is charged exactly what the search showed.
/// </summary>
internal static class StayPricing
{
    /// <summary>The nights of <c>[arrival, departure)</c>.</summary>
    public static IReadOnlyList<DateOnly> Nights(DateOnly arrival, DateOnly departure) =>
        [.. Enumerable.Range(0, departure.DayNumber - arrival.DayNumber).Select(arrival.AddDays)];

    /// <summary>
    /// The plan's price for the room type, or <see langword="null"/> when a night has no base rate (not sellable then).
    /// </summary>
    public static StayPrice? Price(RatePlan plan, RoomTypeId roomType, IReadOnlyList<DateOnly> nights, IReadOnlyDictionary<(RoomTypeId, DateOnly), Money> baseRates)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(nights);
        ArgumentNullException.ThrowIfNull(baseRates);
        if (nights.Count == 0)
        {
            return null;
        }

        var prices = new List<NightPrice>(nights.Count);
        foreach (var night in nights)
        {
            if (!baseRates.TryGetValue((roomType, night), out var baseRate))
            {
                return null;
            }

            prices.Add(new NightPrice(night, plan.PriceFrom(baseRate)));
        }

        return new StayPrice(prices);
    }

    /// <summary>The plans that can be sold: active, and for derived plans an active base plan.</summary>
    public static IReadOnlyList<RatePlan> Sellable(IReadOnlyList<RatePlan> plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        var activeBases = plans.Where(plan => !plan.IsDerived && plan.IsActive).Select(plan => plan.Id).ToHashSet();
        return [.. plans.Where(plan => plan.IsActive && (!plan.IsDerived || activeBases.Contains(plan.ParentRatePlanId!.Value)))];
    }
}
