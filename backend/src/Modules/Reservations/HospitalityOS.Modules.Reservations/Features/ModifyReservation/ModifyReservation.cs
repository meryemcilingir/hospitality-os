using FluentValidation;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;
using HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Reservations.Domain.Rates;
using HospitalityOS.Modules.Reservations.Domain.Reservations;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Features.CreateReservation;
using HospitalityOS.Modules.Reservations.Features.SearchAvailability;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Features.ModifyReservation;

/// <summary>
/// R5: changes dates, room types, rate plans and parties of a confirmed reservation as one atomic release-and-reconsume.
/// <c>lines</c> is the complete new set: an entry with <c>lineId</c> changes that line, one without adds a room, a
/// missing line is removed. Prices follow R10. If the new stay cannot be satisfied (R1, R9, prices) the original stays
/// exactly as it was — the whole transaction rolls back. <c>version</c> is the row version read before (409 when stale).
/// </summary>
internal sealed record ModifyReservation(ReservationId Id, uint Version, DateOnly Arrival, DateOnly Departure, IReadOnlyList<ModifiedLineInput> Lines)
    : ICommand<Result<ReservationResponse>>;

internal sealed record ModifiedLineInput(Guid? LineId, Guid RoomTypeId, Guid RatePlanId, int Adults, int Children);

/// <summary>Body of <c>PUT /api/reservations/{id}</c>.</summary>
internal sealed record ModifyReservationBody(uint Version, DateOnly Arrival, DateOnly Departure, IReadOnlyList<ModifiedLineInput> Lines);

internal sealed class ModifyReservationValidator : AbstractValidator<ModifyReservation>
{
    public ModifyReservationValidator()
    {
        RuleFor(request => request.Departure)
            .GreaterThan(request => request.Arrival).WithMessage("Departure must be after arrival (R2).")
            .Must((request, departure) => departure.DayNumber - request.Arrival.DayNumber <= StayLimits.MaxNights)
            .WithMessage($"At most {StayLimits.MaxNights} nights.");
        RuleFor(request => request.Lines).NotEmpty()
            .Must(lines => lines is null || lines.Count <= CreateReservationValidator.MaxLines).WithMessage($"At most {CreateReservationValidator.MaxLines} rooms per reservation.")
            .Must(lines => lines is null || lines.Where(line => line.LineId is not null).GroupBy(line => line.LineId).All(group => group.Count() == 1))
            .WithMessage("A line may appear once.");
        RuleForEach(request => request.Lines).ChildRules(line =>
        {
            line.RuleFor(item => item.RoomTypeId).NotEmpty();
            line.RuleFor(item => item.RatePlanId).NotEmpty();
            line.RuleFor(item => item.Adults).InclusiveBetween(1, StayLimits.MaxGuests);
            line.RuleFor(item => item.Children).InclusiveBetween(0, StayLimits.MaxGuests);
        });
    }
}

internal sealed class ModifyReservationHandler(
    ReservationsDbContext db,
    ITenantContext tenant,
    IPropertySetupApi setup,
    InventoryConsumption inventory,
    Assignments.RoomAssignments assignments,
    IIntegrationEventPublisher publisher,
    IClock clock)
    : ICommandHandler<ModifyReservation, Result<ReservationResponse>>
{
    public async Task<Result<ReservationResponse>> HandleAsync(ModifyReservation request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var loaded = await PropertyScope.LoadAsync(tenant, setup, clock, cancellationToken, db);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var scope = loaded.Value;
        var reservation = await ReservationLoader.LoadAsync(db, request.Id, scope.PropertyId, cancellationToken);
        if (reservation is null)
        {
            return ReservationsErrors.ReservationNotFound;
        }

        if (reservation.RowVersion != request.Version)
        {
            return ReservationsErrors.StaleVersion;
        }

        if (reservation.Status != ReservationStatus.Confirmed)
        {
            return ReservationsErrors.NotConfirmed;
        }

        if (request.Arrival < scope.Today && request.Arrival != reservation.Arrival)
        {
            return ReservationsErrors.ArrivalInThePast;
        }

        var oldDemand = StayPrice.Demand(reservation.Lines.Select(line => (line.RoomTypeId, line.Nights.Select(night => night.Date))));
        var oldDates = (reservation.Arrival, reservation.Departure);
        var oldShape = reservation.Lines.ToDictionary(line => line.Id, line => (line.RoomTypeId, line.RatePlanId, line.Adults, line.Children));
        var oldLineTypes = reservation.Lines.ToDictionary(line => line.Id, line => line.RoomTypeId);

        var nights = StayPricing.Nights(request.Arrival, request.Departure);
        var context = await BookingContext.LoadAsync(db, setup, scope, request.Arrival, request.Departure, cancellationToken);
        var now = clock.UtcNow;
        var kept = new HashSet<Guid>();
        var added = new List<ReservationLine>();
        foreach (var input in request.Lines)
        {
            var existing = input.LineId is { } lineId ? reservation.Line(lineId) : null;
            if (input.LineId is not null && existing is null)
            {
                return ReservationsErrors.LineNotFound;
            }

            var checkedLine = context.Check(input.RoomTypeId, input.RatePlanId, input.Adults, input.Children);
            if (checkedLine.IsFailure)
            {
                return checkedLine.Error;
            }

            var (type, plan) = checkedLine.Value;

            // R10: same room type and plan keep the snapshot price of the nights that remain; anything else re-prices.
            var samePricing = existing is not null && existing.RoomTypeId == type.Id && existing.RatePlanId == plan.Id;
            var price = context.Price(plan, type.Id, nights, samePricing ? existing!.NightPrices() : null);
            if (price.IsFailure)
            {
                return price.Error;
            }

            var policy = context.Policies[plan.CancellationPolicyId];
            if (existing is not null)
            {
                existing.Change(type.Id, plan, policy, input.Adults, input.Children, price.Value, keepPolicy: existing.RatePlanId == plan.Id);
                kept.Add(existing.Id);
            }
            else
            {
                added.Add(ReservationLine.Create(scope.TenantId, reservation.Id, type.Id, plan, policy, input.Adults, input.Children, price.Value, now));
            }
        }

        var removed = reservation.Lines.Where(line => !kept.Contains(line.Id)).ToList();
        reservation.Modify(request.Arrival, request.Departure, removed, added, now);

        // R5: release the old nights and consume the new ones in one step — net per (room type, night).
        var newDemand = StayPrice.Demand(reservation.Lines.Select(line => (line.RoomTypeId, line.Nights.Select(night => night.Date))));
        var delta = newDemand.Keys.Union(oldDemand.Keys)
            .ToDictionary(key => key, key => newDemand.GetValueOrDefault(key) - oldDemand.GetValueOrDefault(key));
        var applied = await inventory.ApplyAsync(scope.PropertyId, delta, cancellationToken);
        if (applied.IsFailure)
        {
            return applied.Error;
        }

        // Rooms follow the new stay where they still fit (R6, R7); otherwise the line needs a new room.
        await assignments.ReconcileAsync(reservation, oldLineTypes, cancellationToken);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ReservationsErrors.StaleVersion;
        }

        await publisher.PublishAsync(
            new ReservationModified(reservation.Id.Value, Changes(oldDates, oldShape, reservation)),
            cancellationToken);
        return await Assignments.ReservationViews.DescribeAsync(reservation, setup, assignments, cancellationToken);
    }

    private static List<string> Changes(
        (DateOnly Arrival, DateOnly Departure) oldDates,
        Dictionary<Guid, (RoomTypeId Type, RatePlanId Plan, int Adults, int Children)> oldShape,
        Reservation reservation)
    {
        var changes = new List<string>();
        if (oldDates != (reservation.Arrival, reservation.Departure))
        {
            changes.Add(ReservationModified.Dates);
        }

        var newShape = reservation.Lines.ToDictionary(line => line.Id, line => (line.RoomTypeId, line.RatePlanId, line.Adults, line.Children));
        if (!oldShape.Keys.ToHashSet().SetEquals(newShape.Keys) || newShape.Any(pair => oldShape[pair.Key].Type != pair.Value.RoomTypeId))
        {
            changes.Add(ReservationModified.RoomTypes);
        }

        if (newShape.Any(pair => oldShape.TryGetValue(pair.Key, out var old) && old.Plan != pair.Value.RatePlanId))
        {
            changes.Add(ReservationModified.RatePlans);
        }

        if (newShape.Any(pair => oldShape.TryGetValue(pair.Key, out var old) && (old.Adults, old.Children) != (pair.Value.Adults, pair.Value.Children)))
        {
            changes.Add(ReservationModified.Occupancy);
        }

        return changes;
    }
}

internal static class ModifyReservationEndpoint
{
    /// <summary><c>PUT /api/reservations/{id}</c> (reservations.modify): 200, 404, 409 stale version, 422 no availability and others.</summary>
    public static void Map(IEndpointRouteBuilder reservations) =>
        reservations.MapPut(
                "/{id:guid}",
                async (Guid id, ModifyReservationBody body, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(
                        new ModifyReservation(new ReservationId(id), body.Version, body.Arrival, body.Departure, body.Lines),
                        cancellationToken)).ToHttpResult())
            .WithName("ModifyReservation")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Reservations.Modify);
}
