using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Features.CreateReservation;

/// <summary>A reservation of the current property with its lines and the price snapshot (R3).</summary>
internal sealed record GetReservation(ReservationId Id) : IQuery<Result<ReservationResponse>>;

internal sealed class GetReservationHandler(ReservationsDbContext db, ITenantContext tenant, IPropertySetupApi setup)
    : IQueryHandler<GetReservation, Result<ReservationResponse>>
{
    public async Task<Result<ReservationResponse>> HandleAsync(GetReservation request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var reservation = await db.Reservations.AsNoTracking()
            .Include(candidate => candidate.Lines)
            .ThenInclude(line => line.Nights)
            .AsSplitQuery()
            .SingleOrDefaultAsync(candidate => candidate.Id == request.Id && candidate.PropertyId == propertyId, cancellationToken);
        if (reservation is null)
        {
            return ReservationsErrors.ReservationNotFound;
        }

        var codes = (await setup.GetRoomTypesAsync(propertyId, cancellationToken)).ToDictionary(type => type.Id.Value, type => type.Code);
        return ReservationResponse.From(reservation, codes);
    }
}

internal static class GetReservationEndpoint
{
    /// <summary><c>GET /api/reservations/{id}</c> (reservations.view).</summary>
    public static void Map(IEndpointRouteBuilder reservations) =>
        reservations.MapGet(
                "/{id:guid}",
                async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new GetReservation(new ReservationId(id)), cancellationToken)).ToHttpResult())
            .WithName("GetReservation")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(Permissions.Reservations.View);
}
