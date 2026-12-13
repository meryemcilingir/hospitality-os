using Npgsql;

namespace HospitalityOS.IntegrationTests;

/// <summary>Housekeeping rows (raw SQL as <c>hos_app</c>), for tests needing another tenant's tasks.</summary>
public static class HousekeepingSeed
{
    /// <summary>The room's cleanliness (Dirty) and an open departure task for <paramref name="stayId"/>; returns the task id.</summary>
    public static async Task<Guid> SeedCleaningTaskAsync(this PostgresFixture database, SeededHotel hotel, Guid roomId, Guid stayId, DateOnly businessDate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(hotel);
        var taskId = Guid.CreateVersion7();
        await using var connection = new NpgsqlConnection(database.AppConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await HotelSeed.ExecuteAsync(connection, transaction, "SELECT set_config('app.tenant_id', @tenant_id::text, true)", cancellationToken, ("tenant_id", hotel.Tenant.TenantId.Value));
        await HotelSeed.ExecuteAsync(
            connection,
            transaction,
            """
            INSERT INTO housekeeping.room_cleanliness (tenant_id, room_id, property_id, state, updated_at, updated_by)
            VALUES (@tenant_id, @room, @property_id, 'Dirty', now(), NULL)
            ON CONFLICT DO NOTHING;
            INSERT INTO housekeeping.cleaning_tasks (id, tenant_id, property_id, room_id, type, status, assignee_id, priority_score, due_by,
                source_request_id, notes, stay_id, business_date, created_at, started_at, completed_at)
            VALUES (@task, @tenant_id, @property_id, @room, 'Departure', 'Open', NULL, 50, NULL, NULL, NULL, @stay, @date, now(), NULL, NULL);
            """,
            cancellationToken,
            ("task", taskId),
            ("room", roomId),
            ("stay", stayId),
            ("date", businessDate),
            ("tenant_id", hotel.Tenant.TenantId.Value),
            ("property_id", hotel.Tenant.PropertyId.Value));
        await transaction.CommitAsync(cancellationToken);
        return taskId;
    }
}
