using FluentValidation;
using HospitalityOS.BuildingBlocks.Api;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Features.Rates;

/// <summary>Limits of the rate grid.</summary>
internal static class RateGrid
{
    /// <summary>One edit covers at most the inventory horizon plus a day (task 1.3).</summary>
    public const int MaxEditDays = 731;

    /// <summary>One read covers at most a year.</summary>
    public const int MaxReadDays = 366;
}

// ---------- SetDailyRates ----------

/// <summary>
/// Sets the base plan's price for the given room types on every date of <c>[from, to]</c> (inclusive, optionally only
/// on <c>daysOfWeek</c>, ISO 1 = Monday … 7 = Sunday). Existing prices are overwritten; existing reservations keep their
/// snapshot (R3). Dates before the property's current date are refused.
/// </summary>
internal sealed record SetDailyRates(RatePlanId RatePlanId, IReadOnlyList<Guid> RoomTypeIds, DateOnly From, DateOnly To, IReadOnlyList<int>? DaysOfWeek, MoneyDto Amount)
    : ICommand<Result<SetDailyRatesResponse>>;

/// <summary>Body of <c>PUT /api/rate-plans/{id}/daily-rates</c>.</summary>
internal sealed record SetDailyRatesBody(IReadOnlyList<Guid> RoomTypeIds, DateOnly From, DateOnly To, IReadOnlyList<int>? DaysOfWeek, MoneyDto Amount);

/// <summary>How many (room type, date) prices were written.</summary>
internal sealed record SetDailyRatesResponse(int RatesWritten);

internal sealed class SetDailyRatesValidator : AbstractValidator<SetDailyRates>
{
    public SetDailyRatesValidator()
    {
        RuleFor(request => request.RoomTypeIds).NotEmpty().Must(ids => ids is null || ids.All(id => id != Guid.Empty)).WithMessage("Room type ids must not be empty.");
        RuleFor(request => request.To)
            .GreaterThanOrEqualTo(request => request.From).WithMessage("'to' must not be before 'from'.")
            .Must((request, to) => to.DayNumber - request.From.DayNumber < RateGrid.MaxEditDays)
            .WithMessage($"At most {RateGrid.MaxEditDays} days per edit.");
        RuleForEach(request => request.DaysOfWeek).InclusiveBetween(1, 7);
        RuleFor(request => request.Amount).PositiveMoney();
    }
}

internal sealed class SetDailyRatesHandler(ReservationsDbContext db, ITenantContext tenant, IPropertySetupApi setup, IClock clock)
    : ICommandHandler<SetDailyRates, Result<SetDailyRatesResponse>>
{
    public async Task<Result<SetDailyRatesResponse>> HandleAsync(SetDailyRates request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var scope = await PropertyScope.LoadAsync(tenant, setup, clock, cancellationToken, db);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var (tenantId, propertyId, settings, today) = scope.Value;
        var plan = await db.RatePlans.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == request.RatePlanId && candidate.PropertyId == propertyId, cancellationToken);
        if (plan is null)
        {
            return ReservationsErrors.RatePlanNotFound;
        }

        if (plan.IsDerived)
        {
            return ReservationsErrors.RatePlanIsDerived;
        }

        var amount = request.Amount.ToMoneyOrNull()!;
        if (amount.Currency != settings.Currency)
        {
            return ReservationsErrors.CurrencyMismatch;
        }

        if (request.From < today)
        {
            return ReservationsErrors.RatesInThePast;
        }

        var roomTypes = (await setup.GetRoomTypesAsync(propertyId, cancellationToken)).Select(type => type.Id.Value).ToHashSet();
        var roomTypeIds = request.RoomTypeIds.Distinct().ToArray();
        if (!roomTypeIds.All(roomTypes.Contains))
        {
            return ReservationsErrors.RoomTypeNotFound;
        }

        int[] days = request.DaysOfWeek is { Count: > 0 } selected ? [.. selected.Distinct()] : [1, 2, 3, 4, 5, 6, 7];

        // Set-based upsert: one statement for up to 731 days × all room types, instead of tracking thousands of entities.
        var written = await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO reservations.daily_rates (tenant_id, rate_plan_id, room_type_id, date, property_id, amount, currency)
            SELECT {tenantId.Value}, {plan.Id.Value}, room_type_id, day::date, {propertyId.Value}, {amount.Amount}, {amount.Currency}
            FROM unnest({roomTypeIds}::uuid[]) AS room_type_id,
                 generate_series({request.From}::date, {request.To}::date, interval '1 day') AS day
            WHERE extract(isodow FROM day)::int = ANY({days}::int[])
            ON CONFLICT (tenant_id, rate_plan_id, room_type_id, date)
            DO UPDATE SET amount = EXCLUDED.amount, currency = EXCLUDED.currency
            """,
            cancellationToken);
        return new SetDailyRatesResponse(written);
    }
}

// ---------- GetRateGrid ----------

/// <summary>
/// The nightly prices of a plan for the property's room types on <c>[from, to]</c> (inclusive; default: 14 days from the
/// property's current date). For a derived plan the prices are computed from the base plan (percent off); a missing base
/// rate shows as <see langword="null"/>.
/// </summary>
internal sealed record GetRateGrid(RatePlanId RatePlanId, DateOnly? From, DateOnly? To) : IQuery<Result<RateGridResponse>>;

internal sealed record RateGridResponse(Guid RatePlanId, string Currency, DateOnly From, DateOnly To, IReadOnlyList<RateGridRow> RoomTypes);

internal sealed record RateGridRow(Guid RoomTypeId, string Code, string Name, IReadOnlyList<RateGridCell> Rates);

internal sealed record RateGridCell(DateOnly Date, MoneyDto? Amount);

internal sealed class GetRateGridValidator : AbstractValidator<GetRateGrid>
{
    public GetRateGridValidator() =>
        RuleFor(request => request.To)
            .Must((request, to) => request.From is not { } from || to is not { } until || (until >= from && until.DayNumber - from.DayNumber < RateGrid.MaxReadDays))
            .WithMessage($"'to' must not be before 'from'; at most {RateGrid.MaxReadDays} days per read.");
}

internal sealed class GetRateGridHandler(ReservationsDbContext db, ITenantContext tenant, IPropertySetupApi setup, IClock clock)
    : IQueryHandler<GetRateGrid, Result<RateGridResponse>>
{
    public async Task<Result<RateGridResponse>> HandleAsync(GetRateGrid request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var scope = await PropertyScope.LoadAsync(tenant, setup, clock, cancellationToken, db);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var propertyId = scope.Value.PropertyId;
        var plan = await db.RatePlans.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == request.RatePlanId && candidate.PropertyId == propertyId, cancellationToken);
        if (plan is null)
        {
            return ReservationsErrors.RatePlanNotFound;
        }

        var from = request.From ?? scope.Value.Today;
        var to = request.To ?? from.AddDays(13);
        if (to < from || to.DayNumber - from.DayNumber >= RateGrid.MaxReadDays)
        {
            return Error.Validation(
                "request.validation_failed",
                "One or more fields are invalid.",
                [KeyValuePair.Create("to", (IEnumerable<string>)[$"'to' must not be before 'from'; at most {RateGrid.MaxReadDays} days per read."])]);
        }

        var sourcePlan = plan.ParentRatePlanId ?? plan.Id;
        var rates = await db.DailyRates.AsNoTracking()
            .Where(rate => rate.RatePlanId == sourcePlan && rate.Date >= from && rate.Date <= to)
            .ToListAsync(cancellationToken);
        var byKey = rates.ToDictionary(rate => (rate.RoomTypeId, rate.Date), rate => plan.PriceFrom(rate.Amount));

        var roomTypes = await setup.GetRoomTypesAsync(propertyId, cancellationToken);
        var dates = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays).ToList();
        var rows = roomTypes
            .Select(type => new RateGridRow(
                type.Id.Value,
                type.Code,
                type.Name,
                [.. dates.Select(date => new RateGridCell(date, byKey.TryGetValue((type.Id, date), out var price) ? MoneyDto.From(price) : null))]))
            .ToList();
        return new RateGridResponse(plan.Id.Value, scope.Value.Settings.Currency, from, to, rows);
    }
}

internal static class DailyRateEndpoints
{
    /// <summary><c>/api/rate-plans/{id}/daily-rates</c>: the rate grid (rates.manage).</summary>
    public static void Map(IEndpointRouteBuilder plans)
    {
        plans.MapGet(
                "/{id:guid}/daily-rates",
                async (Guid id, DateOnly? from, DateOnly? to, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new GetRateGrid(new RatePlanId(id), from, to), cancellationToken)).ToHttpResult())
            .WithName("GetRateGrid")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Rates.Manage);

        plans.MapPut(
                "/{id:guid}/daily-rates",
                async (Guid id, SetDailyRatesBody body, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(
                        new SetDailyRates(new RatePlanId(id), body.RoomTypeIds, body.From, body.To, body.DaysOfWeek, body.Amount),
                        cancellationToken)).ToHttpResult())
            .WithName("SetDailyRates")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Rates.Manage);
    }
}
