using HospitalityOS.IntegrationTests;
using Npgsql;

namespace HospitalityOS.TenantIsolationTests.Endpoints;

/// <summary>
/// A fingerprint of everything tenant B owns, read as the superuser (past RLS and filters): every tenant table's B
/// rows, B's tenant row, B's user and its sessions. Unchanged before and after a call means A could not write to B.
/// </summary>
internal static class ForeignDataChecksum
{
    public static async Task<string> ComputeAsync(PostgresFixture database, IsolationSeed seed, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(database.SuperuserConnectionString);
        await connection.OpenAsync(cancellationToken);

        var parts = new List<string>();
        foreach (var table in await RlsCatalog.TenantScopedTablesAsync(connection, null, cancellationToken))
        {
            parts.Add(table + "=" + await HashAsync(connection, $"SELECT t::text FROM {table} t WHERE tenant_id = @tenant", seed, cancellationToken));
        }

        parts.Add("platform.tenants=" + await HashAsync(connection, "SELECT t::text FROM platform.tenants t WHERE id = @tenant", seed, cancellationToken));
        parts.Add("identity.users=" + await HashAsync(connection, "SELECT t::text FROM identity.users t WHERE id = @user", seed, cancellationToken));
        parts.Add("identity.sessions=" + await HashAsync(connection, "SELECT t::text FROM identity.sessions t WHERE user_id = @user", seed, cancellationToken));
        return string.Join('\n', parts);
    }

    private static async Task<string> HashAsync(NpgsqlConnection connection, string rowsSql, IsolationSeed seed, CancellationToken cancellationToken)
    {
#pragma warning disable CA2100 // Table names come from the catalog query; values are parameters.
        await using var command = new NpgsqlCommand($"SELECT coalesce(md5(string_agg(row, '|' ORDER BY row)), '') FROM ({rowsSql}) AS rows(row)", connection);
#pragma warning restore CA2100
        command.Parameters.AddWithValue("tenant", seed.B.TenantId.Value);
        command.Parameters.AddWithValue("user", seed.UserB.UserId);
        return (string)(await command.ExecuteScalarAsync(cancellationToken))!;
    }
}
