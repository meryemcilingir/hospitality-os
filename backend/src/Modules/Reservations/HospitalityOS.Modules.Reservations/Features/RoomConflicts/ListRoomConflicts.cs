using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Assignments;
using HospitalityOS.Modules.Reservations.Features.Assignments;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Features.RoomConflicts;

/// <summary>
/// M2 for the out-of-order management screen (task 2.4): every active room segment, from the business date on, that
/// overlaps an out-of-order/out-of-service period of its room — the reservations a block affects and that the front desk
/// must reassign. No guest data (maintenance staff need the room and dates, not the name).
/// </summary>
internal sealed record ListRoomConflicts : IQuery<Result<IReadOnlyList<RoomConflictResponse>>>;

internal sealed record RoomConflictResponse(
    Guid ReservationId,
    string ConfirmationNumber,
    Guid LineId,
    Guid RoomId,
    string? RoomNumber,
    DateOnly From,
    DateOnly To,
    Guid PeriodId,
    string BlockedBy);

internal sealed class ListRoomConflictsHandler(ReservationsDbContext db, ITenantContext tenant, IPropertySetupApi setup, RoomAssignments assignments, IClock clock)
    : IQueryHandler<ListRoomConflicts, Result<IReadOnlyList<RoomConflictResponse>>>
{
    public async Task<Result<IReadOnlyList<RoomConflictResponse>>> HandleAsync(ListRoomConflicts request, CancellationToken cancellationToken)
    {
        var scope = await PropertyScope.LoadAsync(tenant, setup, clock, cancellationToken, db);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var (propertyId, today) = (scope.Value.PropertyId, scope.Value.Today);
        var blocks = await db.RoomBlocks.AsNoTracking()
            .Where(block => block.PropertyId == propertyId && (block.To == null || block.To > today) && (block.To == null || block.From < block.To))
            .ToListAsync(cancellationToken);
        if (blocks.Count == 0)
        {
            return Result.Success<IReadOnlyList<RoomConflictResponse>>([]);
        }

        var rooms = blocks.Select(block => block.RoomId).Distinct().ToList();
        var segments = await db.Assignments.AsNoTracking()
            .Where(segment => segment.PropertyId == propertyId && segment.Status == AssignmentStatus.Active && segment.To > today && rooms.Contains(segment.RoomId))
            .ToListAsync(cancellationToken);
        var reservationIds = segments.Select(segment => segment.ReservationId).Distinct().ToList();
        var numbers = await db.Reservations.AsNoTracking()
            .Where(reservation => reservationIds.Contains(reservation.Id))
            .ToDictionaryAsync(reservation => reservation.Id, reservation => reservation.ConfirmationNumber, cancellationToken);
        var roomNumbers = await assignments.RoomNumbersAsync(propertyId, cancellationToken);

        return Result.Success<IReadOnlyList<RoomConflictResponse>>(
        [
            .. segments
                .Select(segment => (Segment: segment, Block: blocks.FirstOrDefault(block => block.RoomId == segment.RoomId && block.From < segment.To && (block.To is null || segment.From < block.To))))
                .Where(pair => pair.Block is not null)
                .OrderBy(pair => pair.Segment.From)
                .ThenBy(pair => roomNumbers.GetValueOrDefault(pair.Segment.RoomId.Value), StringComparer.Ordinal)
                .Select(pair => new RoomConflictResponse(
                    pair.Segment.ReservationId.Value,
                    numbers.GetValueOrDefault(pair.Segment.ReservationId) ?? string.Empty,
                    pair.Segment.LineId,
                    pair.Segment.RoomId.Value,
                    roomNumbers.GetValueOrDefault(pair.Segment.RoomId.Value),
                    pair.Segment.From,
                    pair.Segment.To,
                    pair.Block!.PeriodId,
                    pair.Block.Kind.ToString())),
        ]);
    }
}

internal static class ListRoomConflictsEndpoint
{
    /// <summary><c>GET /api/reservations/room-conflicts</c> (rooms.set-ooo: the out-of-order screen).</summary>
    public static void Map(IEndpointRouteBuilder reservations) =>
        reservations.MapGet(
                "/room-conflicts",
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new ListRoomConflicts(), cancellationToken)).ToHttpResult())
            .WithName("ListRoomConflicts")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.Rooms.SetOutOfOrder);
}
