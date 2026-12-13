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

namespace HospitalityOS.Modules.FrontDesk.Features.WalkIn;

/// <summary>
/// F3: a guest without a reservation takes a room now — reservation, inventory (R1), assignment (R6) and stay in one
/// transaction (ADR-0016), with the room readiness checks of check-in (M4, F1). Idempotent (E5).
/// </summary>
internal sealed record WalkInGuest(
    Guid RoomId,
    DateOnly Departure,
    Guid RatePlanId,
    int Adults,
    int Children,
    WalkInBooker Booker,
    string? OverrideReason) : ICommand<Result<StayResponse>>, IIdempotentCommand;

internal sealed record WalkInBooker(string FirstName, string LastName, string? Email, string? Phone, string Language, int VipLevel);

internal sealed class WalkInGuestValidator : AbstractValidator<WalkInGuest>
{
    public WalkInGuestValidator()
    {
        RuleFor(request => request.RoomId).NotEmpty();
        RuleFor(request => request.RatePlanId).NotEmpty();
        RuleFor(request => request.Adults).InclusiveBetween(1, 12);
        RuleFor(request => request.Children).InclusiveBetween(0, 12);
        RuleFor(request => request.Booker).NotNull();
        RuleFor(request => request.Booker.FirstName).NotEmpty().MaximumLength(100).When(request => request.Booker is not null);
        RuleFor(request => request.Booker.LastName).NotEmpty().MaximumLength(100).When(request => request.Booker is not null);
        RuleFor(request => request.Booker.Email).EmailAddress().MaximumLength(254).When(request => request.Booker is { Email.Length: > 0 });
        RuleFor(request => request.Booker.Language).NotEmpty().Matches("^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,4})?$").When(request => request.Booker is not null);
        RuleFor(request => request.Booker.VipLevel).InclusiveBetween(0, 3).When(request => request.Booker is not null);
        RuleFor(request => request.OverrideReason).MaximumLength(CheckInOverride.ReasonMaxLength);
    }
}

internal sealed class WalkInGuestHandler(FrontDeskDbContext db, StayOperations operations, IReservationsApi reservations, IPropertySetupApi setup)
    : ICommandHandler<WalkInGuest, Result<StayResponse>>
{
    public async Task<Result<StayResponse>> HandleAsync(WalkInGuest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var day = await operations.OpenDayAsync(cancellationToken);
        if (day.IsFailure)
        {
            return day.Error;
        }

        var roomId = new RoomId(request.RoomId);
        var room = await operations.CheckRoomAsync(roomId, day.Value.Date, request.OverrideReason, cancellationToken);
        if (room.IsFailure)
        {
            return room.Error;
        }

        var businessDate = day.Value.Date;
        var walkIn = await reservations.CreateWalkInAsync(
            new WalkInRequest(
                roomId, request.Departure, new RatePlanId(request.RatePlanId), request.Adults, request.Children, request.Booker.FirstName,
                request.Booker.LastName, request.Booker.Email, request.Booker.Phone, request.Booker.Language, request.Booker.VipLevel),
            businessDate,
            cancellationToken);
        if (walkIn.IsFailure)
        {
            return walkIn.Error;
        }

        var info = walkIn.Value;
        var stay = await operations.StartStayAsync(
            info.ReservationId, info.LineId, info.RoomId, businessDate, info.Departure, isWalkIn: true, info.Vip, room.Value, request.OverrideReason, cancellationToken);
        if (stay.IsFailure)
        {
            return stay.Error;
        }

        await db.SaveChangesAsync(cancellationToken);
        var number = (await setup.GetRoomsAsync(stay.Value.PropertyId, cancellationToken)).SingleOrDefault(candidate => candidate.Id == roomId)?.Number;
        return StayResponse.From(stay.Value, number);
    }
}

internal static class WalkInGuestEndpoint
{
    /// <summary><c>POST /api/stays/walk-in</c> with <c>Idempotency-Key</c> (stays.check-in): 201 with the stay; 422 <c>reservations.no_availability</c> when the room's type is sold out.</summary>
    public static void Map(IEndpointRouteBuilder stays) =>
        stays.MapPost(
                "/walk-in",
                async (WalkInGuest request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(request, cancellationToken)).ToCreated("/api/stays", stay => stay.Id))
            .WithName("WalkInGuest")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Stays.CheckIn);
}
