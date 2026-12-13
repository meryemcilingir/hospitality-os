using FluentValidation;
using HospitalityOS.BuildingBlocks.Api;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Domain;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Inventory;
using HospitalityOS.Modules.Reservations.Domain.Rates;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Features.Rates;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Features.SearchAvailability;

/// <summary>
/// Room types of the current property that fit the party (R9) with the rooms still sellable on every night of
/// <c>[arrival, departure)</c> (R1, R2) and the total price per sellable rate plan. Sold-out types are listed with
/// <c>available = 0</c>, so the UI can show alternatives (flow F-4).
/// </summary>
internal sealed record SearchAvailability(DateOnly Arrival, DateOnly Departure, int Adults, int Children) : IQuery<Result<AvailabilityResponse>>;

internal sealed record AvailabilityResponse(
    DateOnly Arrival,
    DateOnly Departure,
    int Nights,
    int Adults,
    int Children,
    string Currency,
    IReadOnlyList<AvailableRoomType> RoomTypes);

/// <summary><c>available</c>: rooms sellable on every night (the minimum over the stay, never below 0).</summary>
internal sealed record AvailableRoomType(Guid RoomTypeId, string Code, string Name, int MaxOccupancy, int Available, IReadOnlyList<RatePlanOffer> RatePlans);

internal sealed record RatePlanOffer(
    Guid RatePlanId,
    string Code,
    string Name,
    MealPlan MealPlan,
    CancellationPolicyResponse CancellationPolicy,
    MoneyDto Total,
    IReadOnlyList<NightlyAmount> Nightly);

internal sealed record NightlyAmount(DateOnly Date, MoneyDto Amount);

/// <summary>Limits of a stay (search and booking).</summary>
internal static class StayLimits
{
    /// <summary>A stay must fit the inventory horizon.</summary>
    public const int MaxNights = RoomTypeInventory.HorizonDays;

    public const int MaxGuests = 12;
}

internal sealed class SearchAvailabilityValidator : AbstractValidator<SearchAvailability>
{
    public SearchAvailabilityValidator()
    {
        RuleFor(request => request.Departure)
            .GreaterThan(request => request.Arrival).WithMessage("Departure must be after arrival (R2).")
            .Must((request, departure) => departure.DayNumber - request.Arrival.DayNumber <= StayLimits.MaxNights)
            .WithMessage($"At most {StayLimits.MaxNights} nights.");
        RuleFor(request => request.Adults).InclusiveBetween(1, StayLimits.MaxGuests);
        RuleFor(request => request.Children).InclusiveBetween(0, StayLimits.MaxGuests);
    }
}

internal sealed class SearchAvailabilityHandler(ReservationsDbContext db, ITenantContext tenant, IPropertySetupApi setup, IClock clock)
    : IQueryHandler<SearchAvailability, Result<AvailabilityResponse>>
{
    public async Task<Result<AvailabilityResponse>> HandleAsync(SearchAvailability request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var loaded = await PropertyScope.LoadAsync(tenant, setup, clock, cancellationToken, db);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var scope = loaded.Value;
        if (request.Arrival < scope.Today)
        {
            return ReservationsErrors.ArrivalInThePast;
        }

        var nights = StayPricing.Nights(request.Arrival, request.Departure);
        var guests = request.Adults + request.Children;
        var roomTypes = (await setup.GetRoomTypesAsync(scope.PropertyId, cancellationToken))
            .Where(type => type.MaxOccupancy >= guests) // R9
            .ToList();

        var availability = await AvailabilityAsync(scope.PropertyId, request.Arrival, request.Departure, nights.Count, cancellationToken);
        var baseRates = await BaseRatesAsync(scope.PropertyId, request.Arrival, request.Departure, cancellationToken);
        var plans = StayPricing.Sellable(await db.RatePlans.AsNoTracking().Where(plan => plan.PropertyId == scope.PropertyId).ToListAsync(cancellationToken));
        var policies = await db.CancellationPolicies.AsNoTracking()
            .Where(policy => policy.PropertyId == scope.PropertyId)
            .ToDictionaryAsync(policy => policy.Id, cancellationToken);

        var offers = roomTypes
            .Select(type => new AvailableRoomType(
                type.Id.Value,
                type.Code,
                type.Name,
                type.MaxOccupancy,
                availability.TryGetValue(type.Id, out var available) ? Math.Max(available, 0) : 0,
                [
                    .. plans
                        .OrderBy(plan => plan.IsDerived)
                        .ThenBy(plan => plan.Code, StringComparer.Ordinal)
                        .Select(plan => (Plan: plan, Price: StayPricing.Price(plan, type.Id, nights, baseRates)))
                        .Where(offer => offer.Price is not null)
                        .Select(offer => new RatePlanOffer(
                            offer.Plan.Id.Value,
                            offer.Plan.Code,
                            offer.Plan.Name,
                            offer.Plan.MealPlan,
                            CancellationPolicyResponse.From(policies[offer.Plan.CancellationPolicyId]),
                            MoneyDto.From(offer.Price!.Total),
                            [.. offer.Price.Nights.Select(night => new NightlyAmount(night.Date, MoneyDto.From(night.Amount)))])),
                ]))
            .ToList();

        return new AvailabilityResponse(request.Arrival, request.Departure, nights.Count, request.Adults, request.Children, scope.Settings.Currency, offers);
    }

    /// <summary>
    /// Per room type: the minimum of <c>physical − ooo + limit − sold − blocked</c> over the nights (R1); a type missing a
    /// night (outside the horizon) has nothing sellable. One aggregate query over <c>(tenant, property, date)</c>.
    /// </summary>
    private async Task<Dictionary<RoomTypeId, int>> AvailabilityAsync(PropertyId propertyId, DateOnly arrival, DateOnly departure, int nights, CancellationToken cancellationToken)
    {
        var rows = await db.Inventory.AsNoTracking()
            .Where(row => row.PropertyId == propertyId && row.Date >= arrival && row.Date < departure)
            .GroupBy(row => row.RoomTypeId)
            .Select(group => new
            {
                RoomTypeId = group.Key,
                Nights = group.Count(),
                Available = group.Min(row => row.PhysicalCount - row.OutOfOrder + row.OverbookingLimit - row.Sold - row.Blocked),
            })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.RoomTypeId, row => row.Nights == nights ? row.Available : 0);
    }

    private async Task<Dictionary<(RoomTypeId, DateOnly), Money>> BaseRatesAsync(PropertyId propertyId, DateOnly arrival, DateOnly departure, CancellationToken cancellationToken)
    {
        var basePlan = await db.RatePlans.AsNoTracking()
            .Where(plan => plan.PropertyId == propertyId && !plan.IsDerived)
            .Select(plan => (Contracts.RatePlanId?)plan.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (basePlan is not { } planId)
        {
            return [];
        }

        var rates = await db.DailyRates.AsNoTracking()
            .Where(rate => rate.RatePlanId == planId && rate.Date >= arrival && rate.Date < departure)
            .ToListAsync(cancellationToken);
        return rates.ToDictionary(rate => (rate.RoomTypeId, rate.Date), rate => rate.Amount);
    }
}

internal static class SearchAvailabilityEndpoint
{
    /// <summary><c>GET /api/availability?arrival&amp;departure&amp;adults&amp;children</c> (reservations.view).</summary>
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(
                "/api/availability",
                async (DateOnly arrival, DateOnly departure, int? adults, int? children, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new SearchAvailability(arrival, departure, adults ?? 2, children ?? 0), cancellationToken)).ToHttpResult())
            .WithName("SearchAvailability")
            .WithTags("Availability")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Reservations.View);
}
