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
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Features.Inventory;

/// <summary>
/// The inventory of the property's room types on <c>[from, to]</c> (inclusive; default 14 days from today, at most
/// 366): physical, out of order, sold, blocked, overbooking limit and available per night. Nights without a row
/// (outside the horizon) are absent. Each night carries the base plan's (BAR) price of the room type, when set — the
/// availability calendar shows it next to the count (task 1.13, additive).
/// </summary>
internal sealed record GetRoomTypeInventory(DateOnly? From, DateOnly? To) : IQuery<Result<RoomTypeInventoryResponse>>;

internal sealed record RoomTypeInventoryResponse(DateOnly From, DateOnly To, IReadOnlyList<RoomTypeInventoryRow> RoomTypes);

internal sealed record RoomTypeInventoryRow(Guid RoomTypeId, string Code, string Name, IReadOnlyList<InventoryNight> Nights);

internal sealed record InventoryNight(DateOnly Date, int Physical, int OutOfOrder, int Sold, int Blocked, int OverbookingLimit, int Available, MoneyDto? BaseRate = null);

internal sealed class GetRoomTypeInventoryValidator : AbstractValidator<GetRoomTypeInventory>
{
    public const int MaxDays = 366;

    public GetRoomTypeInventoryValidator() =>
        RuleFor(request => request.To)
            .Must((request, to) => request.From is not { } from || to is not { } until || (until >= from && until.DayNumber - from.DayNumber < MaxDays))
            .WithMessage($"'to' must not be before 'from'; at most {MaxDays} days per read.");
}

internal sealed class GetRoomTypeInventoryHandler(ReservationsDbContext db, ITenantContext tenant, IPropertySetupApi setup, IClock clock)
    : IQueryHandler<GetRoomTypeInventory, Result<RoomTypeInventoryResponse>>
{
    public async Task<Result<RoomTypeInventoryResponse>> HandleAsync(GetRoomTypeInventory request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var scope = await PropertyScope.LoadAsync(tenant, setup, clock, cancellationToken, db);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var from = request.From ?? scope.Value.Today;
        var to = request.To ?? from.AddDays(13);
        if (to < from || to.DayNumber - from.DayNumber >= GetRoomTypeInventoryValidator.MaxDays)
        {
            return Error.Validation(
                "request.validation_failed",
                "One or more fields are invalid.",
                [KeyValuePair.Create("to", (IEnumerable<string>)[$"'to' must not be before 'from'; at most {GetRoomTypeInventoryValidator.MaxDays} days per read."])]);
        }

        var propertyId = scope.Value.PropertyId;
        var rows = await db.Inventory.AsNoTracking()
            .Where(row => row.PropertyId == propertyId && row.Date >= from && row.Date <= to)
            .OrderBy(row => row.Date)
            .ToListAsync(cancellationToken);
        var byType = rows.ToLookup(row => row.RoomTypeId);
        var basePlan = await db.RatePlans.AsNoTracking()
            .Where(plan => plan.PropertyId == propertyId && !plan.IsDerived && plan.IsActive)
            .Select(plan => (Contracts.RatePlanId?)plan.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var prices = basePlan is { } planId
            ? (await db.DailyRates.AsNoTracking()
                    .Where(rate => rate.PropertyId == propertyId && rate.RatePlanId == planId && rate.Date >= from && rate.Date <= to)
                    .ToListAsync(cancellationToken))
                .ToDictionary(rate => (rate.RoomTypeId, rate.Date), rate => MoneyDto.From(rate.Amount))
            : [];

        var roomTypes = await setup.GetRoomTypesAsync(propertyId, cancellationToken);
        return new RoomTypeInventoryResponse(
            from,
            to,
            [
                .. roomTypes.Select(type => new RoomTypeInventoryRow(
                    type.Id.Value,
                    type.Code,
                    type.Name,
                    [
                        .. byType[type.Id].Select(row => new InventoryNight(
                            row.Date, row.PhysicalCount, row.OutOfOrder, row.Sold, row.Blocked, row.OverbookingLimit, row.Available, prices.GetValueOrDefault((row.RoomTypeId, row.Date)))),
                    ])),
            ]);
    }
}

internal static class GetRoomTypeInventoryEndpoint
{
    /// <summary><c>GET /api/room-type-inventory?from&amp;to</c> (reservations.view).</summary>
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(
                "/api/room-type-inventory",
                async (DateOnly? from, DateOnly? to, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new GetRoomTypeInventory(from, to), cancellationToken)).ToHttpResult())
            .WithName("GetRoomTypeInventory")
            .WithTags("Inventory")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Reservations.View);
}
