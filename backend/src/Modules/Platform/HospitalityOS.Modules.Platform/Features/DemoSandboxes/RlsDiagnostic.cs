using HospitalityOS.Modules.Platform.Infrastructure.Cloning;
using Npgsql;

namespace HospitalityOS.Modules.Platform.Features.DemoSandboxes;

/// <summary>Rows of one table as the application role sees them: without a tenant context, and in the visitor's hotel.</summary>
internal sealed record RlsTableCount(string Table, string Sql, long WithoutTenant, long InYourHotel);

/// <summary>The diagnostic's answer: the role it ran as, whether it was read-only, and the counts per table.</summary>
internal sealed record RlsDiagnosticResponse(string DatabaseRole, bool ReadOnly, long TotalWithoutTenant, long TotalInYourHotel, IReadOnlyList<RlsTableCount> Tables);

/// <summary>
/// The isolation playground's "SQL without a tenant context" (task 2.11, demo-only, T6): the application role
/// <c>hos_app</c> counts the rows of every tenant table (from the catalog, like the clone) in a READ ONLY transaction,
/// first with no <c>app.tenant_id</c> — RLS shows nothing — then with the visitor's own hotel. Fixed SQL, no input
/// reaches it but the verified sandbox's tenant id.
/// </summary>
internal sealed class RlsDiagnostic(NpgsqlDataSource app, TenantCloner cloner)
{
    public async Task<RlsDiagnosticResponse> RunAsync(Guid hotel, CancellationToken cancellationToken)
    {
        await using var connection = await app.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", connection, transaction))
        {
            await readOnly.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        // Tenant tables only: identity.users is global by design (ADR-0013) and has no tenant to isolate.
        var tables = (await cloner.TablesAsync(connection, transaction, cancellationToken).ConfigureAwait(false))
            .Where(table => table.QualifiedName != CloneCatalog.UsersTable)
            .ToList();
        var counts = new List<RlsTableCount>();
        var withoutTenant = await CountAsync(connection, transaction, tables, tenant: null, cancellationToken).ConfigureAwait(false);
        var inHotel = await CountAsync(connection, transaction, tables, hotel, cancellationToken).ConfigureAwait(false);
        foreach (var table in tables)
        {
            counts.Add(new RlsTableCount(table.QualifiedName, $"SELECT count(*) FROM {table.QualifiedName};", withoutTenant[table.QualifiedName], inHotel[table.QualifiedName]));
        }

        string role;
        await using (var who = new NpgsqlCommand("SELECT current_user", connection, transaction))
        {
            role = (string)(await who.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;
        }

        await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
        return new RlsDiagnosticResponse(role, true, counts.Sum(count => count.WithoutTenant), counts.Sum(count => count.InYourHotel), counts);
    }

    private static async Task<Dictionary<string, long>> CountAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, List<CloneTable> tables, Guid? tenant, CancellationToken cancellationToken)
    {
        await using var batch = new NpgsqlBatch(connection, transaction);
        var setting = new NpgsqlBatchCommand("SELECT set_config('app.tenant_id', @tenant, true)");
        setting.Parameters.AddWithValue("tenant", tenant?.ToString() ?? string.Empty);
        batch.BatchCommands.Add(setting);
        foreach (var table in tables)
        {
            batch.BatchCommands.Add(new NpgsqlBatchCommand($"SELECT count(*) FROM {table.Sql}"));
        }

        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        await using var reader = await batch.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
        foreach (var table in tables)
        {
            await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
            counts[table.QualifiedName] = reader.GetInt64(0);
            await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
        }

        return counts;
    }
}
