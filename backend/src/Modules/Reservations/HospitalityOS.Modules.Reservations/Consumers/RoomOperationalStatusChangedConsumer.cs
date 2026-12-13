using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.Modules.Maintenance.Contracts.IntegrationEvents;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Reservations.Domain.Assignments;
using HospitalityOS.Modules.Reservations.Domain.Blocks;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Consumers;

/// <summary>
/// A Maintenance period started or ended (2.3). Start: the local block (M3: no new assignments), for OOO the room type's
/// <c>out_of_order</c> +1 for each night (M1 — reality wins, nothing is reassigned), then one
/// <c>inventory-conflict-detected</c> for the nights that break R1 or hold an active assignment of the room (M2; reason
/// <c>RoomOutOfOrder</c> critical, <c>RoomOutOfService</c> warning — owner, 2026-12-13). End (M5): the remaining OOO nights
/// are given back and the block shortened. Idempotent: the inbox, and a known period is not applied twice.
/// </summary>
internal sealed class RoomOperationalStatusChangedConsumer(ReservationsDbContext db, IPropertySetupApi setup, IIntegrationEventPublisher publisher)
    : IIntegrationEventHandler<RoomOperationalStatusChanged>
{
    public async Task HandleAsync(RoomOperationalStatusChanged integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId)
        {
            return;
        }

        if (integrationEvent.State == "InService")
        {
            await EndAsync(integrationEvent, cancellationToken);
            return;
        }

        if (await db.RoomBlocks.AnyAsync(block => block.PeriodId == integrationEvent.PeriodId, cancellationToken))
        {
            return;
        }

        var roomId = new RoomId(integrationEvent.RoomId);
        var room = (await setup.GetRoomsAsync(propertyId, cancellationToken)).SingleOrDefault(candidate => candidate.Id == roomId)
            ?? throw new InvalidOperationException($"Room {integrationEvent.RoomId} is unknown to PropertySetup.");
        var kind = integrationEvent.State == "OutOfOrder" ? RoomBlockKind.OutOfOrder : RoomBlockKind.OutOfService;
        var from = integrationEvent.From;
        var to = integrationEvent.To ?? DateOnly.MaxValue;
        db.RoomBlocks.Add(RoomBlock.Create(context.TenantId, propertyId, integrationEvent.PeriodId, roomId, room.RoomTypeId, kind, from, integrationEvent.To));

        var dates = new SortedSet<DateOnly>();
        if (kind == RoomBlockKind.OutOfOrder)
        {
            // M1: reality wins — applied even where it breaks R1.
            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE reservations.room_type_inventory SET out_of_order = out_of_order + 1
                WHERE tenant_id = {context.TenantId.Value} AND room_type_id = {room.RoomTypeId.Value} AND date >= {from} AND date < {to}
                """,
                cancellationToken);
            dates.UnionWith(await db.Inventory.AsNoTracking()
                .Where(row => row.RoomTypeId == room.RoomTypeId && row.Date >= from && row.Date < to
                    && row.Sold + row.Blocked > row.PhysicalCount - row.OutOfOrder + row.OverbookingLimit)
                .Select(row => row.Date)
                .ToListAsync(cancellationToken));
        }

        // M2: active assignments of the room inside the period — flagged, never silently reassigned.
        var affected = await db.Assignments.AsNoTracking()
            .Where(assignment => assignment.RoomId == roomId && assignment.Status == AssignmentStatus.Active && assignment.From < to && from < assignment.To)
            .ToListAsync(cancellationToken);
        foreach (var assignment in affected)
        {
            for (var night = Max(assignment.From, from); night < assignment.To && night < to; night = night.AddDays(1))
            {
                dates.Add(night);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        if (dates.Count > 0)
        {
            await publisher.PublishAsync(
                new InventoryConflictDetected(
                    room.RoomTypeId.Value,
                    [.. dates],
                    kind == RoomBlockKind.OutOfOrder ? InventoryConflictDetected.RoomOutOfOrder : InventoryConflictDetected.RoomOutOfService,
                    [.. affected.Select(assignment => assignment.ReservationId.Value).Distinct()],
                    roomId.Value),
                cancellationToken);
        }
    }

    /// <summary>M5: from <c>From</c> on the room is back; OOO nights up to the former end are given back.</summary>
    private async Task EndAsync(RoomOperationalStatusChanged integrationEvent, CancellationToken cancellationToken)
    {
        var block = await db.RoomBlocks.SingleOrDefaultAsync(candidate => candidate.PeriodId == integrationEvent.PeriodId, cancellationToken);
        if (block is null || (block.To is { } end && end <= integrationEvent.From))
        {
            return; // unknown or already ended there
        }

        var returnFrom = Max(integrationEvent.From, block.From);
        if (block.Kind == RoomBlockKind.OutOfOrder)
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE reservations.room_type_inventory SET out_of_order = out_of_order - 1
                WHERE tenant_id = {block.TenantId.Value} AND room_type_id = {block.RoomTypeId.Value}
                  AND date >= {returnFrom} AND date < {block.To!.Value} AND out_of_order > 0
                """,
                cancellationToken);
        }

        block.EndAt(returnFrom);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;
}
