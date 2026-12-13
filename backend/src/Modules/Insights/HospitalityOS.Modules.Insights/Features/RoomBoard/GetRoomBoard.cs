using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.Insights.Features.RoomBoard;

/// <summary>The Live Room Board of the selected property (also the resync after a reconnect, realtime.md §5).</summary>
internal sealed record GetRoomBoard : IQuery<Result<RoomBoardResponse>>;

internal sealed class GetRoomBoardHandler(Board board, ITenantContext tenant) : IQueryHandler<GetRoomBoard, Result<RoomBoardResponse>>
{
    public async Task<Result<RoomBoardResponse>> HandleAsync(GetRoomBoard request, CancellationToken cancellationToken) =>
        tenant.PropertyId is { } propertyId ? await board.ReadAsync(propertyId, cancellationToken) : TenancyErrors.PropertyContextMissing;
}

internal static class RoomBoardEndpoints
{
    /// <summary><c>GET /api/insights/room-board</c> (hk.board.view).</summary>
    public static void Map(IEndpointRouteBuilder insights) =>
        insights.MapGet(
                "/room-board",
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new GetRoomBoard(), cancellationToken)).ToHttpResult())
            .WithName("GetRoomBoard")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.Housekeeping.BoardView);
}
