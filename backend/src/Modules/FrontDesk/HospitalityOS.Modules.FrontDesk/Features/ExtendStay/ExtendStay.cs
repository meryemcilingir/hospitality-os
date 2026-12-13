using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;
using HospitalityOS.Modules.FrontDesk.Features.Common;
using HospitalityOS.Modules.FrontDesk.Features.Stays;
using HospitalityOS.Modules.FrontDesk.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.FrontDesk.Features.ExtendStay;

/// <summary>
/// F4: the in-house guest stays longer — inventory for the added nights (R1), the room's segment (R6) and the stay's
/// departure change together (ADR-0016). When the current room is taken for the added nights nothing changes and the
/// answer proposes free rooms to move to (<c>extended: false</c>) instead of failing silently.
/// </summary>
internal sealed record ExtendStay(Guid StayId, DateOnly Departure) : ICommand<Result<ExtendStayResponse>>;

/// <summary>Body of <c>POST /api/stays/{id}/extension</c>.</summary>
internal sealed record ExtendStayBody(DateOnly Departure);

internal sealed record ExtendStayResponse(bool Extended, StayResponse Stay, IReadOnlyList<ProposedRoom> ProposedRooms);

internal sealed record ProposedRoom(Guid RoomId, string Number);

internal sealed class ExtendStayHandler(
    FrontDeskDbContext db,
    StayOperations operations,
    IReservationsApi reservations,
    IPropertySetupApi setup,
    IIntegrationEventPublisher publisher)
    : ICommandHandler<ExtendStay, Result<ExtendStayResponse>>
{
    public async Task<Result<ExtendStayResponse>> HandleAsync(ExtendStay request, CancellationToken cancellationToken)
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
        var outcome = await reservations.ExtendStayAsync(stay.ReservationId, stay.LineId, request.Departure, day.Value.Date, cancellationToken);
        if (outcome.IsFailure)
        {
            return outcome.Error;
        }

        var rooms = (await setup.GetRoomsAsync(stay.PropertyId, cancellationToken)).ToDictionary(room => room.Id, room => room.Number);
        if (!outcome.Value.Extended)
        {
            return new ExtendStayResponse(
                false,
                StayResponse.From(stay, rooms.GetValueOrDefault(stay.CurrentRoomId)),
                [.. outcome.Value.ProposedRooms.Select(room => new ProposedRoom(room.Value, rooms.GetValueOrDefault(room) ?? string.Empty))]);
        }

        var previous = stay.ExpectedDeparture;
        stay.ExtendTo(request.Departure);
        await db.SaveChangesAsync(cancellationToken);
        await publisher.PublishAsync(new StayExtended(stay.Id, stay.CurrentRoomId.Value, previous, stay.ExpectedDeparture), cancellationToken);
        return new ExtendStayResponse(true, StayResponse.From(stay, rooms.GetValueOrDefault(stay.CurrentRoomId)), []);
    }
}

internal static class ExtendStayEndpoint
{
    /// <summary><c>POST /api/stays/{id}/extension</c> (stays.extend): 200 with <c>extended</c> and, if false, proposed rooms; 422 no availability.</summary>
    public static void Map(IEndpointRouteBuilder stays) =>
        stays.MapPost(
                "/{id:guid}/extension",
                async (Guid id, ExtendStayBody body, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new ExtendStay(id, body.Departure), cancellationToken)).ToHttpResult())
            .WithName("ExtendStay")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Stays.Extend);
}
