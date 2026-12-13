using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Idempotency;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Billing.Contracts;
using HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;
using HospitalityOS.Modules.FrontDesk.Features.Common;
using HospitalityOS.Modules.FrontDesk.Features.Stays;
using HospitalityOS.Modules.FrontDesk.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.FrontDesk.Features.CheckOut;

/// <summary>
/// F6: checks the guest out — the folio closes with balance 0 (Billing) and the stay checks out, atomically (ADR-0016).
/// A balance ≠ 0 answers 422 <c>billing.balance_not_zero</c> and nothing changes. The room becomes vacant; the
/// reservation's status, the release of the nights of an early departure (F7), housekeeping and guest access follow from
/// <c>frontdesk.stay-checked-out</c>. Idempotent (E5).
/// </summary>
internal sealed record CheckOutGuest(Guid StayId) : ICommand<Result<StayResponse>>, IIdempotentCommand;

internal sealed class CheckOutGuestHandler(
    FrontDeskDbContext db,
    StayOperations operations,
    IBillingApi billing,
    IPropertySetupApi setup,
    IIntegrationEventPublisher publisher,
    IClock clock)
    : ICommandHandler<CheckOutGuest, Result<StayResponse>>
{
    public async Task<Result<StayResponse>> HandleAsync(CheckOutGuest request, CancellationToken cancellationToken)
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

        // ADR-0016: the Billing part enlists in this unit of work.
        var closed = await billing.CloseFolioForCheckOutAsync(stay.PropertyId, stay.Id, cancellationToken);
        if (closed.IsFailure)
        {
            return closed.Error;
        }

        var businessDate = day.Value.Date;
        var early = stay.CheckOut(businessDate, clock.UtcNow);
        await operations.VacateAsync(stay.CurrentRoomId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await publisher.PublishAsync(
            new StayCheckedOut(stay.Id, stay.ReservationId.Value, stay.LineId, stay.CurrentRoomId.Value, businessDate, stay.ExpectedDeparture, early),
            cancellationToken);
        var number = (await setup.GetRoomsAsync(stay.PropertyId, cancellationToken)).SingleOrDefault(room => room.Id == stay.CurrentRoomId)?.Number;
        return StayResponse.From(stay, number);
    }
}

internal static class CheckOutGuestEndpoint
{
    /// <summary><c>POST /api/stays/{id}/check-out</c> with <c>Idempotency-Key</c> (stays.check-out): 200; 422 when the balance is not 0.</summary>
    public static void Map(IEndpointRouteBuilder stays) =>
        stays.MapPost(
                "/{id:guid}/check-out",
                async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new CheckOutGuest(id), cancellationToken)).ToHttpResult())
            .WithName("CheckOutGuest")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Stays.CheckOut);
}
