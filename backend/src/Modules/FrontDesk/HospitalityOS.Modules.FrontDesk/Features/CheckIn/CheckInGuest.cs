using FluentValidation;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Idempotency;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.Modules.FrontDesk.Domain.Stays;
using HospitalityOS.Modules.FrontDesk.Features.Common;
using HospitalityOS.Modules.FrontDesk.Features.Stays;
using HospitalityOS.Modules.FrontDesk.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.FrontDesk.Features.CheckIn;

/// <summary>
/// Checks a reservation line in (F1, F2, M4) — an atomic stay operation (ADR-0016): the reservation becomes
/// <c>InHouse</c> (Reservations, with the business date as parameter), the stay is created and the room occupied in one
/// transaction. Folio opening and guest access follow from <c>frontdesk.stay-checked-in</c>. Idempotent (E5).
/// </summary>
internal sealed record CheckInGuest(Guid ReservationId, Guid LineId, string? OverrideReason) : ICommand<Result<StayResponse>>, IIdempotentCommand;

internal sealed class CheckInGuestValidator : AbstractValidator<CheckInGuest>
{
    public CheckInGuestValidator()
    {
        RuleFor(request => request.ReservationId).NotEmpty();
        RuleFor(request => request.LineId).NotEmpty();
        RuleFor(request => request.OverrideReason).MaximumLength(CheckInOverride.ReasonMaxLength);
    }
}

internal sealed class CheckInGuestHandler(FrontDeskDbContext db, StayOperations operations, IReservationsApi reservations, IPropertySetupApi setup)
    : ICommandHandler<CheckInGuest, Result<StayResponse>>
{
    public async Task<Result<StayResponse>> HandleAsync(CheckInGuest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var day = await operations.OpenDayAsync(cancellationToken);
        if (day.IsFailure)
        {
            return day.Error;
        }

        var businessDate = day.Value.Date;
        var reservationId = new ReservationId(request.ReservationId);

        // Readiness of the assigned room first: nothing is written when M4 or F1 refuses.
        var line = await reservations.GetLineAsync(reservationId, request.LineId, cancellationToken);
        RoomReadinessInfo? room = null;
        if (line?.RoomId is { } assigned)
        {
            var checkedRoom = await operations.CheckRoomAsync(assigned, businessDate, request.OverrideReason, cancellationToken);
            if (checkedRoom.IsFailure)
            {
                return checkedRoom.Error;
            }

            room = checkedRoom.Value;
        }

        // ADR-0016: the Reservations part enlists in this unit of work; any later failure rolls it back too.
        var checkIn = await reservations.CheckInAsync(reservationId, request.LineId, businessDate, cancellationToken);
        if (checkIn.IsFailure)
        {
            return checkIn.Error;
        }

        var info = checkIn.Value;
        var stay = await operations.StartStayAsync(
            reservationId, request.LineId, info.RoomId, businessDate, info.Departure, isWalkIn: false, info.Vip,
            room ?? new RoomReadinessInfo(OperationalState.InService, CleanlinessState.Unknown), request.OverrideReason, cancellationToken);
        if (stay.IsFailure)
        {
            return stay.Error;
        }

        await db.SaveChangesAsync(cancellationToken);
        var number = (await setup.GetRoomsAsync(stay.Value.PropertyId, cancellationToken)).SingleOrDefault(candidate => candidate.Id == info.RoomId)?.Number;
        return StayResponse.From(stay.Value, number);
    }
}

internal static class CheckInGuestEndpoint
{
    /// <summary>
    /// <c>POST /api/stays</c> with <c>Idempotency-Key</c> (stays.check-in): 201 with the stay; 422 <c>frontdesk.room_not_ready</c>
    /// asks to confirm with <c>overrideReason</c>; 422 <c>frontdesk.room_out_of_service</c> (M4) cannot be overridden.
    /// </summary>
    public static void Map(IEndpointRouteBuilder stays) =>
        stays.MapPost(
                string.Empty,
                async (CheckInGuest request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(request, cancellationToken)).ToCreated("/api/stays", stay => stay.Id))
            .WithName("CheckInGuest")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Stays.CheckIn);
}
