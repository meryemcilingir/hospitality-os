using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;
using HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Reservations.Domain.Reservations;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Features.CreateReservation;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.Reservations.Features.Assignments;

// ---------- AssignRoom ----------

/// <summary>
/// Assigns a room to a line of a confirmed reservation for its whole stay, replacing the line's current room (R6, R7).
/// <c>allowTypeChange</c> records an explicit upgrade/downgrade; the inventory stays counted on the booked type.
/// </summary>
internal sealed record AssignRoom(ReservationId ReservationId, Guid LineId, Guid RoomId, bool AllowTypeChange) : ICommand<Result<ReservationResponse>>;

/// <summary>Body of <c>PUT /api/reservations/{id}/lines/{lineId}/room</c>.</summary>
internal sealed record AssignRoomBody(Guid RoomId, bool AllowTypeChange);

internal sealed class AssignRoomHandler(
    ReservationsDbContext db,
    ITenantContext tenant,
    IPropertySetupApi setup,
    RoomAssignments assignments,
    IIntegrationEventPublisher publisher)
    : ICommandHandler<AssignRoom, Result<ReservationResponse>>
{
    public async Task<Result<ReservationResponse>> HandleAsync(AssignRoom request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var reservation = await ReservationLoader.LoadAsync(db, request.ReservationId, propertyId, cancellationToken);
        if (reservation is null)
        {
            return ReservationsErrors.ReservationNotFound;
        }

        var line = reservation.Line(request.LineId);
        if (line is null)
        {
            return ReservationsErrors.LineNotFound;
        }

        if (reservation.Status != ReservationStatus.Confirmed)
        {
            return ReservationsErrors.NotConfirmed;
        }

        var current = (await assignments.ActiveOfAsync(reservation, cancellationToken)).Where(segment => segment.LineId == line.Id).ToList();
        foreach (var segment in current)
        {
            await assignments.ReleaseAsync(segment, cancellationToken);
        }

        var assigned = await assignments.AssignAsync(
            reservation, line, new RoomId(request.RoomId), request.AllowTypeChange, reservation.Arrival, reservation.Departure, [.. current.Select(segment => segment.Id)], cancellationToken);
        if (assigned.IsFailure)
        {
            return assigned.Error;
        }

        var saved = await assignments.SaveAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        var assignment = assigned.Value;
        await publisher.PublishAsync(
            new RoomAssigned(reservation.Id.Value, line.Id, assignment.RoomId.Value, assignment.From, assignment.To, assignment.IsTypeChange, reservation.ExpectedArrivalTime),
            cancellationToken);
        return await ReservationViews.DescribeAsync(reservation, setup, assignments, cancellationToken);
    }
}

// ---------- UnassignRoom ----------

/// <summary>Releases the room of a line of a confirmed reservation (the segment is cancelled).</summary>
internal sealed record UnassignRoom(ReservationId ReservationId, Guid LineId) : ICommand<Result<ReservationResponse>>;

internal sealed class UnassignRoomHandler(ReservationsDbContext db, ITenantContext tenant, IPropertySetupApi setup, RoomAssignments assignments)
    : ICommandHandler<UnassignRoom, Result<ReservationResponse>>
{
    public async Task<Result<ReservationResponse>> HandleAsync(UnassignRoom request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var reservation = await ReservationLoader.LoadAsync(db, request.ReservationId, propertyId, cancellationToken);
        if (reservation?.Line(request.LineId) is not { } line)
        {
            return reservation is null ? ReservationsErrors.ReservationNotFound : ReservationsErrors.LineNotFound;
        }

        if (reservation.Status != ReservationStatus.Confirmed)
        {
            return ReservationsErrors.NotConfirmed;
        }

        foreach (var segment in (await assignments.ActiveOfAsync(reservation, cancellationToken)).Where(segment => segment.LineId == line.Id))
        {
            await assignments.ReleaseAsync(segment, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return await ReservationViews.DescribeAsync(reservation, setup, assignments, cancellationToken);
    }
}

// ---------- SuggestRooms ----------

/// <summary>
/// Auto-suggest (task 1.7): active rooms of the line's room type that are free for the whole stay (R6), by floor and
/// number. Rooms of other types are not suggested — an upgrade is a deliberate choice (R7).
/// </summary>
internal sealed record SuggestRooms(ReservationId ReservationId, Guid LineId) : IQuery<Result<IReadOnlyList<RoomSuggestion>>>;

internal sealed record RoomSuggestion(Guid RoomId, string Number, int Floor);

internal sealed class SuggestRoomsHandler(ReservationsDbContext db, ITenantContext tenant, IPropertySetupApi setup, RoomAssignments assignments)
    : IQueryHandler<SuggestRooms, Result<IReadOnlyList<RoomSuggestion>>>
{
    public async Task<Result<IReadOnlyList<RoomSuggestion>>> HandleAsync(SuggestRooms request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var reservation = await ReservationLoader.LoadAsync(db, request.ReservationId, propertyId, cancellationToken);
        if (reservation?.Line(request.LineId) is not { } line)
        {
            return reservation is null ? ReservationsErrors.ReservationNotFound : ReservationsErrors.LineNotFound;
        }

        var suggestions = new List<RoomSuggestion>();
        foreach (var room in (await setup.GetRoomsAsync(propertyId, cancellationToken)).Where(room => room.IsActive && room.RoomTypeId == line.RoomTypeId))
        {
            var own = (await assignments.ActiveOfAsync(reservation, cancellationToken)).Where(segment => segment.LineId == line.Id).Select(segment => segment.Id).ToList();
            if (!await assignments.IsTakenAsync(room.Id, reservation.Arrival, reservation.Departure, own, cancellationToken))
            {
                suggestions.Add(new RoomSuggestion(room.Id.Value, room.Number, room.Floor));
            }
        }

        return suggestions;
    }
}

/// <summary>Reservation responses with their active room assignments.</summary>
internal static class ReservationViews
{
    public static async Task<ReservationResponse> DescribeAsync(Reservation reservation, IPropertySetupApi setup, RoomAssignments assignments, CancellationToken cancellationToken)
    {
        var codes = (await setup.GetRoomTypesAsync(reservation.PropertyId, cancellationToken)).ToDictionary(type => type.Id.Value, type => type.Code);
        var active = await assignments.ActiveOfAsync(reservation, cancellationToken);
        return ReservationResponse.From(
            reservation, codes, active, await assignments.RoomNumbersAsync(reservation.PropertyId, cancellationToken), await assignments.BlockedSegmentsAsync(active, cancellationToken));
    }
}

internal static class RoomAssignmentEndpoints
{
    /// <summary><c>/api/reservations/{id}/lines/{lineId}/room</c> (PUT assign, DELETE unassign) and <c>…/room-suggestions</c> (reservations.assign-room).</summary>
    public static void Map(IEndpointRouteBuilder reservations)
    {
        reservations.MapPut(
                "/{id:guid}/lines/{lineId:guid}/room",
                async (Guid id, Guid lineId, AssignRoomBody body, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new AssignRoom(new ReservationId(id), lineId, body.RoomId, body.AllowTypeChange), cancellationToken)).ToHttpResult())
            .WithName("AssignRoom")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Reservations.AssignRoom);

        reservations.MapDelete(
                "/{id:guid}/lines/{lineId:guid}/room",
                async (Guid id, Guid lineId, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new UnassignRoom(new ReservationId(id), lineId), cancellationToken)).ToHttpResult())
            .WithName("UnassignRoom")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Reservations.AssignRoom);

        reservations.MapGet(
                "/{id:guid}/lines/{lineId:guid}/room-suggestions",
                async (Guid id, Guid lineId, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new SuggestRooms(new ReservationId(id), lineId), cancellationToken)).ToHttpResult())
            .WithName("SuggestRooms")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(Permissions.Reservations.AssignRoom);
    }
}
