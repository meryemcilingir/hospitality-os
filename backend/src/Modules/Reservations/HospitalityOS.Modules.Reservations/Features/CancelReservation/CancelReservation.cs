using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Domain;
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
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.Reservations.Features.CancelReservation;

/// <summary>
/// R4: cancels a confirmed reservation, releases the inventory of all its nights in the same transaction and records
/// the penalty computed from the <b>snapshot</b> policies (R3) as due — before arrival there is no folio to post it to.
/// Publishes <c>reservations.reservation-cancelled</c>.
/// </summary>
internal sealed record CancelReservation(ReservationId Id) : ICommand<Result<ReservationResponse>>;

internal sealed class CancelReservationHandler(
    ReservationsDbContext db,
    ITenantContext tenant,
    IPropertySetupApi setup,
    InventoryConsumption inventory,
    Assignments.RoomAssignments assignments,
    IIntegrationEventPublisher publisher,
    IClock clock)
    : ICommandHandler<CancelReservation, Result<ReservationResponse>>
{
    public async Task<Result<ReservationResponse>> HandleAsync(CancelReservation request, CancellationToken cancellationToken)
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

        if (reservation.Status != ReservationStatus.Confirmed)
        {
            return ReservationsErrors.NotConfirmed;
        }

        var now = clock.UtcNow;
        var penalty = Penalties.Due(reservation, scope.Settings, now);
        var release = StayPrice.Demand(reservation.Lines.Select(line => (line.RoomTypeId, line.Nights.Select(night => night.Date))))
            .ToDictionary(pair => pair.Key, pair => -pair.Value);
        var released = await inventory.ApplyAsync(scope.PropertyId, release, cancellationToken);
        if (released.IsFailure)
        {
            return released.Error;
        }

        reservation.Cancel(penalty.Amount, now);
        await assignments.CancelAllAsync(reservation, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await publisher.PublishAsync(new ReservationCancelled(reservation.Id.Value, penalty.Amount, penalty.Currency), cancellationToken);

        return await Assignments.ReservationViews.DescribeAsync(reservation, setup, assignments, cancellationToken);
    }
}

/// <summary>Penalties from the snapshot policies (R4, F10).</summary>
internal static class Penalties
{
    /// <summary>
    /// The penalty due at <paramref name="now"/>: per line, nothing before the line's deadline — arrival at the
    /// property's check-in time, local, minus the free hours — otherwise first night, percent of the line total, or the
    /// fixed amount.
    /// </summary>
    /// <remarks>A no-show (F10) is past every deadline: <paramref name="noShow"/> charges regardless of the clock.</remarks>
    public static Money Due(Reservation reservation, PropertySettingsInfo settings, DateTimeOffset now, bool noShow = false)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        ArgumentNullException.ThrowIfNull(settings);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId);
        var arrivalLocal = reservation.Arrival.ToDateTime(settings.CheckInTime);
        var arrival = new DateTimeOffset(arrivalLocal, zone.GetUtcOffset(arrivalLocal));
        var total = Money.Zero(reservation.Currency);
        foreach (var line in reservation.Lines)
        {
            if (!noShow && now < arrival.AddHours(-line.Policy.FreeUntilHoursBeforeArrival))
            {
                continue;
            }

            total += line.Policy.PenaltyType switch
            {
                PenaltyType.FirstNight => line.Nights.OrderBy(night => night.Date).First().Amount,
                PenaltyType.Percent => line.Total.Multiply(line.Policy.PenaltyValue / 100m),
                PenaltyType.Fixed => Money.Of(line.Policy.PenaltyValue, reservation.Currency),
                _ => throw new InvalidOperationException($"Unknown penalty type {line.Policy.PenaltyType}."),
            };
        }

        return total;
    }
}

internal static class CancelReservationEndpoint
{
    /// <summary><c>POST /api/reservations/{id}/cancellation</c> (reservations.cancel): 200 with the cancelled reservation and its penalty.</summary>
    public static void Map(IEndpointRouteBuilder reservations) =>
        reservations.MapPost(
                "/{id:guid}/cancellation",
                async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new CancelReservation(new ReservationId(id)), cancellationToken)).ToHttpResult())
            .WithName("CancelReservation")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Reservations.Cancel);
}
