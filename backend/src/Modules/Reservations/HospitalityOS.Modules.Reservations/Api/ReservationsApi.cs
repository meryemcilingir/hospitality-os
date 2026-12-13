using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Reservations.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Assignments;
using HospitalityOS.Modules.Reservations.Domain.Reservations;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Api;

/// <summary>
/// <see cref="IReservationsApi"/>: runs in the caller's unit of work (the module DbContexts share the scope's connection and
/// transaction), so FrontDesk's atomic stay operations (ADR-0016) commit or roll back as one.
/// </summary>
internal sealed class ReservationsApi(ReservationsDbContext db, ITenantContext tenant, IClock clock) : IReservationsApi
{
    public async Task<ReservationLineInfo?> GetLineAsync(ReservationId reservationId, Guid lineId, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return null;
        }

        var reservation = await db.Reservations.AsNoTracking().Include(candidate => candidate.Lines)
            .SingleOrDefaultAsync(candidate => candidate.Id == reservationId && candidate.PropertyId == propertyId, cancellationToken);
        if (reservation?.Line(lineId) is not { } line)
        {
            return null;
        }

        var room = await ActiveSegmentOnAsync(lineId, reservation.Arrival, cancellationToken);
        return new ReservationLineInfo(
            reservation.Id, line.Id, reservation.ConfirmationNumber, reservation.Status.ToString(), reservation.Arrival, reservation.Departure,
            line.RoomTypeId, room?.RoomId, reservation.Booker.VipLevel > 0);
    }

    public async Task<Result<CheckInInfo>> CheckInAsync(ReservationId reservationId, Guid lineId, DateOnly businessDate, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var reservation = await ReservationLoader.LoadAsync(db, reservationId, propertyId, cancellationToken);
        if (reservation is null)
        {
            return ReservationsErrors.ReservationNotFound;
        }

        if (reservation.Line(lineId) is null)
        {
            return ReservationsErrors.LineNotFound;
        }

        if (reservation.Status is not (ReservationStatus.Confirmed or ReservationStatus.InHouse))
        {
            return ReservationsErrors.NotConfirmed;
        }

        // F1: arrival = business date. An earlier arrival not yet audited is still on that business date (late arrival);
        // after night audit it is a no-show.
        if (reservation.Arrival != businessDate)
        {
            return ReservationsErrors.ArrivalNotToday;
        }

        var segment = await ActiveSegmentOnAsync(lineId, businessDate, cancellationToken);
        if (segment is null)
        {
            return ReservationsErrors.NoRoomAssigned;
        }

        reservation.CheckIn(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return new CheckInInfo(segment.RoomId, reservation.Arrival, reservation.Departure, reservation.Booker.VipLevel > 0);
    }

    private Task<RoomAssignment?> ActiveSegmentOnAsync(Guid lineId, DateOnly night, CancellationToken cancellationToken) =>
        db.Assignments.AsNoTracking().SingleOrDefaultAsync(
            assignment => assignment.LineId == lineId && assignment.Status == AssignmentStatus.Active && assignment.From <= night && night < assignment.To,
            cancellationToken);
}
