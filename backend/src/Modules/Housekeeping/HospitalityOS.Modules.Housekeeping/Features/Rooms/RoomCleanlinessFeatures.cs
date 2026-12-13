using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Housekeeping.Contracts;
using HospitalityOS.Modules.Housekeeping.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Housekeeping.Features.Rooms;

/// <summary>A room's cleanliness; <c>State</c> is <see langword="null"/> while Housekeeping has no record of the room.</summary>
internal sealed record RoomCleanlinessResponse(Guid RoomId, string Number, int Floor, RoomCleanlinessState? State, DateTimeOffset? UpdatedAt);

/// <summary>The cleanliness dimension of every active room of the selected property, by floor and number.</summary>
internal sealed record ListRoomCleanliness : IQuery<Result<IReadOnlyList<RoomCleanlinessResponse>>>;

internal sealed class ListRoomCleanlinessHandler(HousekeepingDbContext db, ITenantContext tenant, IPropertySetupApi setup)
    : IQueryHandler<ListRoomCleanliness, Result<IReadOnlyList<RoomCleanlinessResponse>>>
{
    public async Task<Result<IReadOnlyList<RoomCleanlinessResponse>>> HandleAsync(ListRoomCleanliness request, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var rooms = await setup.GetRoomsAsync(propertyId, cancellationToken);
        var states = await db.Rooms.AsNoTracking().Where(room => room.PropertyId == propertyId).ToDictionaryAsync(room => room.RoomId, cancellationToken);
        return Result.Success<IReadOnlyList<RoomCleanlinessResponse>>(
        [
            .. rooms.Where(room => room.IsActive).Select(room => states.TryGetValue(room.Id, out var state)
                ? new RoomCleanlinessResponse(room.Id.Value, room.Number, room.Floor, state.State, state.UpdatedAt)
                : new RoomCleanlinessResponse(room.Id.Value, room.Number, room.Floor, null, null)),
        ]);
    }
}

internal static class RoomCleanlinessEndpoints
{
    /// <summary><c>GET /api/housekeeping/rooms</c> (hk.board.view).</summary>
    public static void Map(IEndpointRouteBuilder rooms) =>
        rooms.MapGet(
                string.Empty,
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new ListRoomCleanliness(), cancellationToken)).ToHttpResult())
            .WithName("ListRoomCleanliness")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.Housekeeping.BoardView);
}
