using System.Text.Json;
using HospitalityOS.IntegrationTests;
using Npgsql;

namespace HospitalityOS.Modules.Reservations.Tests;

/// <summary>Reads a property's inventory through the API and through SQL (superuser) for the inventory tests.</summary>
internal static class InventoryApi
{
    /// <summary>Physical counts per room type code for one night (types without a row are absent).</summary>
    public static async Task<Dictionary<string, JsonElement>> NightAsync(HttpClient client, DateOnly date, CancellationToken cancellationToken)
    {
        var response = await client.GetJsonAsync($"/api/room-type-inventory?from={date:O}&to={date:O}", cancellationToken);
        return response.Body.GetProperty("roomTypes").EnumerateArray()
            .Where(row => row.GetProperty("nights").GetArrayLength() == 1)
            .ToDictionary(row => row.GetProperty("code").GetString()!, row => row.GetProperty("nights")[0]);
    }

    public static async Task<long> RowCountAsync(PostgresFixture database, Guid roomTypeId, CancellationToken cancellationToken) =>
        await SqlHelpers.ScalarAsync<long>(
            database.SuperuserConnectionString,
            "SELECT count(*) FROM reservations.room_type_inventory WHERE room_type_id = @type",
            cancellationToken,
            ("type", roomTypeId));

    public static async Task ExecuteAsync(PostgresFixture database, string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(database.SuperuserConnectionString);
        await connection.OpenAsync(cancellationToken);
#pragma warning disable CA2100 // Test SQL; values are parameters.
        await using var command = new NpgsqlCommand(sql, connection);
#pragma warning restore CA2100
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
