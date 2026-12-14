using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.FrontDesk.Features.Common;
using HospitalityOS.Modules.FrontDesk.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.FrontDesk.Features.Stays;

// ---------- GetStay ----------

internal sealed record GetStay(Guid Id) : IQuery<Result<StayResponse>>;

internal sealed class GetStayHandler(FrontDeskDbContext db, ITenantContext tenant, IPropertySetupApi setup) : IQueryHandler<GetStay, Result<StayResponse>>
{
    public async Task<Result<StayResponse>> HandleAsync(GetStay request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var stay = await db.Stays.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == request.Id && candidate.PropertyId == propertyId, cancellationToken);
        if (stay is null)
        {
            return FrontDeskErrors.StayNotFound;
        }

        var number = (await setup.GetRoomsAsync(propertyId, cancellationToken)).SingleOrDefault(room => room.Id == stay.CurrentRoomId)?.Number;
        return StayResponse.From(stay, number);
    }
}

// ---------- GetBusinessDay ----------

/// <summary>The property's business date, whether night audit is running and the property's time zone.</summary>
internal sealed record GetBusinessDay : IQuery<Result<BusinessDayResponse>>;

/// <summary><c>TimeZoneId</c> (IANA, additive since task 2.5/2.6): the staff header shows the property's local time.</summary>
internal sealed record BusinessDayResponse(DateOnly Date, string Status, string TimeZoneId);

internal sealed class GetBusinessDayHandler(ITenantContext tenant, BusinessDates businessDates) : IQueryHandler<GetBusinessDay, Result<BusinessDayResponse>>
{
    public async Task<Result<BusinessDayResponse>> HandleAsync(GetBusinessDay request, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        // A read-only query: the first-time insert of the business day happens in commands; here a missing day reads as
        // "not configured" only when the property has no settings.
        var day = await businessDates.PeekAsync(propertyId, cancellationToken);
        return day is null ? FrontDeskErrors.PropertyNotConfigured : new BusinessDayResponse(day.Value.Date, day.Value.Status, day.Value.TimeZoneId);
    }
}

internal static class StayEndpoints
{
    /// <summary><c>GET /api/stays/{id}</c> and <c>GET /api/business-day</c> (reservations.view).</summary>
    public static void Map(IEndpointRouteBuilder endpoints, IEndpointRouteBuilder stays)
    {
        stays.MapGet(
                "/{id:guid}",
                async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new GetStay(id), cancellationToken)).ToHttpResult())
            .WithName("GetStay")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(Permissions.Reservations.View);

        endpoints.MapGet(
                "/api/business-day",
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new GetBusinessDay(), cancellationToken)).ToHttpResult())
            .WithName("GetBusinessDay")
            .WithTags("Business day")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Reservations.View);
    }
}
