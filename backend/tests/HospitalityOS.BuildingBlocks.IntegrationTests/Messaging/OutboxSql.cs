using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.IntegrationTests;
using Npgsql;

namespace HospitalityOS.BuildingBlocks.IntegrationTests.Messaging;

/// <summary>Reads and pokes the probe outbox like an operator would, as <c>hos_platform</c> (cross-tenant).</summary>
internal static class OutboxSql
{
    public sealed record Row(Guid Id, Guid TenantId, Guid? PropertyId, string Type, int SchemaVersion, string? CorrelationId, Guid? CausationId,
        string ActorType, string Status, int Attempts, DateTimeOffset NextAttemptAt, DateTimeOffset? ProcessedAt, string? LastError, string Payload);

    public static async Task<Row?> FindAsync(PostgresFixture database, Guid id, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(database.PlatformConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            SELECT id, tenant_id, property_id, type, schema_version, correlation_id, causation_id, actor_type, status, attempts,
                   next_attempt_at, processed_at, last_error, payload::text
            FROM messaging_probe.outbox_messages WHERE id = @id
            """,
            connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new Row(
            reader.GetGuid(0), reader.GetGuid(1), reader.IsDBNull(2) ? null : reader.GetGuid(2), reader.GetString(3), reader.GetInt32(4),
            reader.IsDBNull(5) ? null : reader.GetString(5), reader.IsDBNull(6) ? null : reader.GetGuid(6), reader.GetString(7),
            reader.GetString(8), reader.GetInt32(9), reader.GetFieldValue<DateTimeOffset>(10),
            reader.IsDBNull(11) ? null : reader.GetFieldValue<DateTimeOffset>(11), reader.IsDBNull(12) ? null : reader.GetString(12),
            reader.GetString(13));
    }

    public static async Task<Guid?> FindByNoteAsync(PostgresFixture database, string type, Guid noteId, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(database.PlatformConnectionString);
        await connection.OpenAsync(cancellationToken);
        return await connection.ScalarAsync<Guid?>(
            "SELECT id FROM messaging_probe.outbox_messages WHERE type = @type AND payload->>'noteId' = @note",
            null,
            cancellationToken,
            ("type", type),
            ("note", noteId.ToString()));
    }

    public static async Task ExecuteAsync(PostgresFixture database, string sql, Guid id, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(database.PlatformConnectionString);
        await connection.OpenAsync(cancellationToken);
#pragma warning disable CA2100 // Constant test SQL; values are parameters.
        await using var command = new NpgsqlCommand(sql, connection);
#pragma warning restore CA2100
        command.Parameters.AddWithValue("id", id);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Successful handlings of a note per consumer, read as the tenant (RLS applies).</summary>
    public static Task<long> HandledAsync(PostgresFixture database, TenantId tenantId, Guid noteId, string consumer, CancellationToken cancellationToken) =>
        TenantSql.ScalarAsync<long>(
            database,
            tenantId,
            "SELECT count(*) FROM messaging_probe.handled WHERE note_id = @note AND consumer = @consumer",
            cancellationToken,
            ("note", noteId),
            ("consumer", consumer));
}
