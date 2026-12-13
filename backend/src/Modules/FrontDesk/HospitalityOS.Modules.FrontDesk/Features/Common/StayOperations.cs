using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;
using HospitalityOS.Modules.FrontDesk.Domain.BusinessDays;
using HospitalityOS.Modules.FrontDesk.Domain.Occupancy;
using HospitalityOS.Modules.FrontDesk.Domain.Stays;
using HospitalityOS.Modules.FrontDesk.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.FrontDesk.Features.Common;

/// <summary>Steps shared by check-in and walk-in: the open business day, room readiness (M4, F1), occupancy and the stay.</summary>
internal sealed class StayOperations(
    FrontDeskDbContext db,
    ITenantContext tenant,
    BusinessDates businessDates,
    IRoomReadiness readiness,
    IIntegrationEventPublisher publisher,
    ICurrentUser currentUser,
    IClock clock)
{
    /// <summary>The open business day of the selected property (422 without settings, 409 during night audit).</summary>
    public async Task<Result<BusinessDay>> OpenDayAsync(CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var day = await businessDates.CurrentAsync(propertyId, cancellationToken);
        if (day is null)
        {
            return FrontDeskErrors.PropertyNotConfigured;
        }

        return day.IsOpen ? day : FrontDeskErrors.NightAuditRunning;
    }

    /// <summary>
    /// M4: out of order / out of service blocks the check-in. F1: a room that is not clean or inspected needs
    /// <paramref name="overrideReason"/>; the confirmed override is audited (returned to be recorded with the stay).
    /// </summary>
    public async Task<Result<RoomReadinessInfo>> CheckRoomAsync(RoomId roomId, string? overrideReason, CancellationToken cancellationToken)
    {
        var room = await readiness.GetAsync(tenant.PropertyId!.Value, roomId, cancellationToken);
        if (room.Operational != OperationalState.InService)
        {
            return FrontDeskErrors.RoomOutOfService;
        }

        return room.NeedsCleaningOverride && string.IsNullOrWhiteSpace(overrideReason) ? FrontDeskErrors.RoomNotReady : room;
    }

    /// <summary>Creates the in-house stay, occupies the room, records an F1 override and publishes the events. Not saved.</summary>
    public async Task<Result<Stay>> StartStayAsync(
        ReservationId reservationId,
        Guid lineId,
        RoomId roomId,
        DateOnly businessDate,
        DateOnly departure,
        bool isWalkIn,
        bool vip,
        RoomReadinessInfo room,
        string? overrideReason,
        CancellationToken cancellationToken)
    {
        var tenantId = tenant.RequireTenantId();
        var propertyId = tenant.PropertyId!.Value;
        if (await db.Stays.AnyAsync(stay => stay.LineId == lineId, cancellationToken))
        {
            return FrontDeskErrors.AlreadyCheckedIn;
        }

        var now = clock.UtcNow;
        var occupancy = await db.Occupancy.SingleOrDefaultAsync(candidate => candidate.RoomId == roomId, cancellationToken);
        if (occupancy is { State: OccupancyState.Occupied })
        {
            return FrontDeskErrors.RoomOccupied;
        }

        var stay = Stay.CheckIn(tenantId, propertyId, reservationId, lineId, roomId, businessDate, departure, isWalkIn, vip, currentUser.UserId, now);
        db.Stays.Add(stay);
        if (occupancy is null)
        {
            occupancy = RoomOccupancy.Vacant(tenantId, propertyId, roomId, now);
            db.Occupancy.Add(occupancy);
        }

        occupancy.Occupy(stay.Id, now);
        if (room.NeedsCleaningOverride)
        {
            db.CheckInOverrides.Add(CheckInOverride.Record(tenantId, propertyId, stay.Id, roomId, room.Cleanliness.ToString(), overrideReason!, currentUser.UserId, now));
        }

        await publisher.PublishAsync(
            new StayCheckedIn(stay.Id, reservationId.Value, lineId, roomId.Value, GuestIds: [], vip, businessDate, departure, isWalkIn),
            cancellationToken);
        await publisher.PublishAsync(new RoomOccupancyChanged(roomId.Value, RoomOccupancyChanged.Occupied, stay.Id), cancellationToken);
        return stay;
    }
}
