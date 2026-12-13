using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Assignments;
using HospitalityOS.Modules.Reservations.Domain.Reservations;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalityOS.Modules.Reservations.Features.Assignments;

/// <summary>
/// Room assignment rules shared by the assignment endpoints, modification (R5), cancellation and the FrontDesk
/// operations (check-in, walk-in, extension, room move): R6 (no overlapping active segments per room — checked here,
/// guarded by the <c>EXCLUDE</c> constraint) and R7 (type match unless recorded).
/// </summary>
internal sealed class RoomAssignments(ReservationsDbContext db, ITenantContext tenant, IPropertySetupApi setup, ICurrentUser currentUser, IClock clock)
{
    /// <summary>The active segments of the reservation's lines.</summary>
    public Task<List<Domain.Assignments.RoomAssignment>> ActiveOfAsync(Reservation reservation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        return db.Assignments
            .Where(assignment => assignment.ReservationId == reservation.Id && assignment.Status == AssignmentStatus.Active)
            .OrderBy(assignment => assignment.From)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Whether the room has an active segment overlapping <c>[from, to)</c> other than <paramref name="except"/>.</summary>
    public Task<bool> IsTakenAsync(RoomId roomId, DateOnly from, DateOnly to, IReadOnlyCollection<Guid> except, CancellationToken cancellationToken) =>
        db.Assignments.AnyAsync(
            assignment => assignment.RoomId == roomId && assignment.Status == AssignmentStatus.Active
                && assignment.From < to && from < assignment.To && !except.Contains(assignment.Id),
            cancellationToken);

    /// <summary>
    /// Assigns <paramref name="roomId"/> to the line for <c>[from, to)</c>: the room must be an active room of the property
    /// (404 / 422), of the line's type unless <paramref name="allowTypeChange"/> (R7, 422), and free (R6, 409). Not saved.
    /// </summary>
    public async Task<Result<Domain.Assignments.RoomAssignment>> AssignAsync(
        Reservation reservation,
        ReservationLine line,
        RoomId roomId,
        bool allowTypeChange,
        DateOnly from,
        DateOnly to,
        IReadOnlyCollection<Guid> replacing,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        ArgumentNullException.ThrowIfNull(line);
        var room = (await setup.GetRoomsAsync(reservation.PropertyId, cancellationToken)).SingleOrDefault(candidate => candidate.Id == roomId);
        if (room is null)
        {
            return ReservationsErrors.RoomNotFound;
        }

        if (!room.IsActive)
        {
            return ReservationsErrors.RoomInactive;
        }

        var typeChange = room.RoomTypeId != line.RoomTypeId;
        if (typeChange && !allowTypeChange)
        {
            return ReservationsErrors.RoomTypeMismatch;
        }

        if (await IsTakenAsync(roomId, from, to, replacing, cancellationToken))
        {
            return ReservationsErrors.RoomAlreadyAssigned;
        }

        var assignment = Domain.Assignments.RoomAssignment.Create(
            tenant.RequireTenantId(), reservation.PropertyId, reservation.Id, line.Id, roomId, room.RoomTypeId, typeChange, from, to, currentUser.UserId, clock.UtcNow);
        db.Assignments.Add(assignment);
        return assignment;
    }

    /// <summary>
    /// Saves, translating the <c>EXCLUDE</c> constraint (23P01, or 40P01 when two conflicting inserts deadlock: a concurrent
    /// assignment won the race, R6) into 409
    /// <c>reservations.room_already_assigned</c>.
    /// </summary>
    public async Task<Result> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (Exception exception) when (PostgresErrors.Is(exception, PostgresErrorCodes.ExclusionViolation, PostgresErrorCodes.DeadlockDetected))
        {
            // Concurrent conflicting inserts wait on each other's tuple in the exclusion index; PostgreSQL may resolve that
            // as a deadlock (40P01, which Npgsql's execution strategy wraps as a transient failure) instead of 23P01 —
            // either way this request lost the race for the room (seen in CI).
            return ReservationsErrors.RoomAlreadyAssigned;
        }
    }

    /// <summary>
    /// After a modification (R5): a segment stays — moved to the new dates — only if its line still exists, the room still
    /// fits the line's type (same type, or a recorded upgrade/downgrade of a line whose type did not change, R7) and the
    /// room is free for the new period (R6). Every other segment is cancelled and returned (the line needs a new room).
    /// </summary>
    public async Task<IReadOnlyList<Domain.Assignments.RoomAssignment>> ReconcileAsync(
        Reservation reservation,
        IReadOnlyDictionary<Guid, PropertySetup.Contracts.RoomTypeId> oldLineTypes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        ArgumentNullException.ThrowIfNull(oldLineTypes);
        var cancelled = new List<Domain.Assignments.RoomAssignment>();
        foreach (var assignment in await ActiveOfAsync(reservation, cancellationToken))
        {
            var line = reservation.Line(assignment.LineId);
            var typeFits = line is not null
                && (assignment.RoomTypeId == line.RoomTypeId
                    || (assignment.IsTypeChange && oldLineTypes.TryGetValue(line.Id, out var oldType) && oldType == line.RoomTypeId));
            if (typeFits && !await IsTakenAsync(assignment.RoomId, reservation.Arrival, reservation.Departure, [assignment.Id], cancellationToken))
            {
                assignment.Reschedule(reservation.Arrival, reservation.Departure);
            }
            else
            {
                assignment.Cancel();
                cancelled.Add(assignment);
            }
        }

        return cancelled;
    }

    /// <summary>Cancels every active segment of the reservation (cancellation, no-show).</summary>
    public async Task CancelAllAsync(Reservation reservation, CancellationToken cancellationToken)
    {
        foreach (var assignment in await ActiveOfAsync(reservation, cancellationToken))
        {
            assignment.Cancel();
        }
    }

    public async Task<IReadOnlyDictionary<Guid, string>> RoomNumbersAsync(PropertyId propertyId, CancellationToken cancellationToken) =>
        (await setup.GetRoomsAsync(propertyId, cancellationToken)).ToDictionary(room => room.Id.Value, room => room.Number);
}
