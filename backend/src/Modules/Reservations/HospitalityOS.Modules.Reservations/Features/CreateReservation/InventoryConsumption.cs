using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Inventory;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HospitalityOS.Modules.Reservations.Features.CreateReservation;

/// <summary>
/// Rule R1 (data-and-persistence.md §4.1): consumes rooms per (room type, night) inside the command's transaction with
/// optimistic concurrency on <c>xmin</c>, and releases rooms (R4, R5, F7) the same way. A concurrent writer makes <c>SaveChanges</c> fail with a concurrency
/// exception; the attempt is rolled back to a savepoint (its row locks released), the rows are re-read and checked
/// again — up to <see cref="MaxRetries"/> retries with small jitter — then <c>reservations.no_availability</c>.
/// </summary>
/// <remarks>
/// Read committed: every retry re-reads the latest committed counts, so a loser of the race normally fails the R1
/// check on its first retry ("just sold"). Rows are updated in key order (EF orders modifications by key), which keeps
/// two multi-night bookings from deadlocking each other; a deadlock would be retried like a conflict.
/// </remarks>
internal sealed partial class InventoryConsumption(ReservationsDbContext db, ILogger<InventoryConsumption> logger)
{
    public const int MaxRetries = 3;

    private const string Savepoint = "r1_inventory";

    public Task<Result> ConsumeAsync(PropertyId propertyId, IReadOnlyDictionary<(RoomTypeId RoomType, DateOnly Night), int> demand, CancellationToken cancellationToken) =>
        ApplyAsync(propertyId, demand, cancellationToken);

    /// <summary>
    /// Applies a change per (room type, night): positive values consume (checked against R1), negative values release
    /// (R4, R5, F7). All or nothing: one failed night writes nothing (R5 "the original remains unchanged").
    /// </summary>
    public async Task<Result> ApplyAsync(PropertyId propertyId, IReadOnlyDictionary<(RoomTypeId RoomType, DateOnly Night), int> delta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(delta);
        var demand = delta.Where(pair => pair.Value != 0).ToDictionary(pair => pair.Key, pair => pair.Value);
        if (demand.Count == 0)
        {
            return Result.Success();
        }

        var transaction = db.Database.CurrentTransaction ?? throw new InvalidOperationException("Inventory is consumed inside a unit of work.");
        var types = demand.Keys.Select(key => key.RoomType).Distinct().ToList();
        var first = demand.Keys.Min(key => key.Night);
        var last = demand.Keys.Max(key => key.Night);

        for (var attempt = 0; ; attempt++)
        {
            await transaction.CreateSavepointAsync(Savepoint, cancellationToken);
            var rows = await db.Inventory
                .Where(row => row.PropertyId == propertyId && types.Contains(row.RoomTypeId) && row.Date >= first && row.Date <= last)
                .ToListAsync(cancellationToken);
            var byKey = rows.ToDictionary(row => (row.RoomTypeId, row.Date));

            foreach (var ((roomType, night), rooms) in demand)
            {
                byKey.TryGetValue((roomType, night), out var row);
                if (rooms < 0)
                {
                    // A released night without an inventory row (outside the horizon) has nothing to give back.
                    row?.Release(-rooms);
                    continue;
                }

                if (row is null || !row.CanSell(rooms))
                {
                    Detach(rows);
                    await transaction.RollbackToSavepointAsync(Savepoint, cancellationToken);
                    return ReservationsErrors.NoAvailability;
                }

                row.Sell(rooms);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                Detach(rows);
                return Result.Success();
            }
            catch (Exception exception) when (IsRetryable(exception))
            {
                Detach(rows);
                await transaction.RollbackToSavepointAsync(Savepoint, cancellationToken);
                if (attempt >= MaxRetries)
                {
                    LogGaveUp(logger, attempt + 1);
                    return ReservationsErrors.NoAvailability;
                }

                LogConflict(logger, attempt + 1);
                await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(5, 25 * (attempt + 1))), cancellationToken);
            }
        }
    }

    private static bool IsRetryable(Exception exception) =>
        exception is DbUpdateConcurrencyException
        || PostgresErrors.Is(exception, Npgsql.PostgresErrorCodes.DeadlockDetected); // also when wrapped as a transient failure

    private void Detach(IEnumerable<RoomTypeInventory> rows)
    {
        foreach (var row in rows)
        {
            db.Entry(row).State = EntityState.Detached;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Inventory changed concurrently (attempt {Attempt}); re-reading (R1)")]
    private static partial void LogConflict(ILogger logger, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Inventory still contended after {Attempts} attempts; answering no availability (R1)")]
    private static partial void LogGaveUp(ILogger logger, int attempts);
}
