using FluentValidation;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;
using HospitalityOS.Modules.FrontDesk.Domain.Stays;
using HospitalityOS.Modules.FrontDesk.Features.Common;
using HospitalityOS.Modules.FrontDesk.Features.Stays;
using HospitalityOS.Modules.FrontDesk.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.FrontDesk.Features.MoveRoom;

/// <summary>
/// F5: the in-house guest changes rooms from the business date on — the assignment segments (R6, R7), the stay's room
/// and the occupancy of both rooms change in one transaction (ADR-0016). The target room passes the readiness checks of
/// check-in (M4, F1). The old room's cleanliness (→ Dirty) follows from <c>frontdesk.stay-room-moved</c> (Housekeeping, 2.1).
/// </summary>
internal sealed record MoveRoom(Guid StayId, Guid RoomId, string Reason, bool AllowTypeChange, string? OverrideReason) : ICommand<Result<StayResponse>>;

/// <summary>Body of <c>POST /api/stays/{id}/room-move</c>.</summary>
internal sealed record MoveRoomBody(Guid RoomId, string Reason, bool AllowTypeChange, string? OverrideReason);

internal sealed class MoveRoomValidator : AbstractValidator<MoveRoom>
{
    public MoveRoomValidator()
    {
        RuleFor(request => request.RoomId).NotEmpty();
        RuleFor(request => request.Reason).NotEmpty().MaximumLength(200);
        RuleFor(request => request.OverrideReason).MaximumLength(CheckInOverride.ReasonMaxLength);
    }
}

internal sealed class MoveRoomHandler(
    FrontDeskDbContext db,
    StayOperations operations,
    IReservationsApi reservations,
    IPropertySetupApi setup,
    IIntegrationEventPublisher publisher)
    : ICommandHandler<MoveRoom, Result<StayResponse>>
{
    public async Task<Result<StayResponse>> HandleAsync(MoveRoom request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var day = await operations.OpenDayAsync(cancellationToken);
        if (day.IsFailure)
        {
            return day.Error;
        }

        var found = await operations.InHouseStayAsync(request.StayId, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var stay = found.Value;
        var target = new RoomId(request.RoomId);
        var room = await operations.CheckRoomAsync(target, day.Value.Date, request.OverrideReason, cancellationToken);
        if (room.IsFailure)
        {
            return room.Error;
        }

        var moved = await reservations.MoveRoomAsync(stay.ReservationId, stay.LineId, target, request.AllowTypeChange, day.Value.Date, cancellationToken);
        if (moved.IsFailure)
        {
            return moved.Error;
        }

        var from = stay.CurrentRoomId;
        stay.MoveTo(target);
        var occupancy = await operations.MoveOccupancyAsync(stay, from, target, cancellationToken);
        if (occupancy.IsFailure)
        {
            return occupancy.Error;
        }

        await db.SaveChangesAsync(cancellationToken);
        await publisher.PublishAsync(new StayRoomMoved(stay.Id, from.Value, target.Value, day.Value.Date, request.Reason), cancellationToken);
        var number = (await setup.GetRoomsAsync(stay.PropertyId, cancellationToken)).SingleOrDefault(candidate => candidate.Id == target)?.Number;
        return StayResponse.From(stay, number);
    }
}

internal static class MoveRoomEndpoint
{
    /// <summary><c>POST /api/stays/{id}/room-move</c> (stays.move): 200 with the stay in its new room; 409 room taken or occupied.</summary>
    public static void Map(IEndpointRouteBuilder stays) =>
        stays.MapPost(
                "/{id:guid}/room-move",
                async (Guid id, MoveRoomBody body, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new MoveRoom(id, body.RoomId, body.Reason, body.AllowTypeChange, body.OverrideReason), cancellationToken)).ToHttpResult())
            .WithName("MoveRoom")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Stays.Move);
}
