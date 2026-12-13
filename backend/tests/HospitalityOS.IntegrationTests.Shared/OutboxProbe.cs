using System.Text.Json;
using HospitalityOS.BuildingBlocks.Tenancy;
using Npgsql;

namespace HospitalityOS.IntegrationTests;

/// <summary>Reads a tenant's outbox rows as the superuser, to assert that a command published its events (E1).</summary>
public static class OutboxProbe
{
    /// <summary>Payloads of the events of <paramref name="eventType"/> in schema <paramref name="schema"/> for the tenant, oldest first.</summary>
    public static async Task<IReadOnlyList<JsonElement>> EventsAsync(
        this PostgresFixture database,
        string schema,
        string eventType,
        TenantId tenantId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(database);
        await using var connection = new NpgsqlConnection(database.SuperuserConnectionString);
        await connection.OpenAsync(cancellationToken);
#pragma warning disable CA2100 // Schema is a test constant; values are parameters.
        await using var command = new NpgsqlCommand(
            $"SELECT payload::text FROM \"{schema}\".outbox_messages WHERE tenant_id = @tenant AND type = @type ORDER BY sequence",
            connection);
#pragma warning restore CA2100
        command.Parameters.AddWithValue("tenant", tenantId.Value);
        command.Parameters.AddWithValue("type", eventType);
        var payloads = new List<JsonElement>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            payloads.Add(JsonDocument.Parse(reader.GetString(0)).RootElement.Clone());
        }

        return payloads;
    }
}
