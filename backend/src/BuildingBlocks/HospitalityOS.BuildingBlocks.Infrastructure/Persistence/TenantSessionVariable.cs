using System.Data.Common;
using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Writes the tenant into the PostgreSQL setting <c>app.tenant_id</c> that the RLS policies read
/// (docs/01-architecture/multi-tenancy.md §4).
/// </summary>
/// <remarks>
/// <c>set_config(name, value, is_local =&gt; true)</c> is <c>SET LOCAL</c> with a bind parameter instead of string
/// concatenation. The value lives only until the transaction ends (commit or rollback), so a pooled connection never
/// carries a tenant into the next request. Plain <c>SET</c> (session scope) would leak; a test proves both.
/// </remarks>
internal static class TenantSessionVariable
{
    public const string Name = "app.tenant_id";

    private const string SetTenantSql = "SELECT set_config('" + Name + "', @tenant_id, true)";

    // SET TRANSACTION must be the first statement of the transaction, so it goes in the same round trip, first.
    private const string SetReadOnlyAndTenantSql = "SET TRANSACTION READ ONLY; " + SetTenantSql;

    public static async Task ApplyAsync(
        DbConnection connection,
        DbTransaction transaction,
        TenantId tenantId,
        TransactionMode mode,
        CancellationToken cancellationToken)
    {
        await using var command = CreateCommand(connection, transaction, tenantId, mode);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Only <c>SET TRANSACTION READ ONLY</c> (tenant-less units of work set no tenant).</summary>
    public static async Task ApplyReadOnlyAsync(DbConnection connection, DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SET TRANSACTION READ ONLY";
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public static void Apply(DbConnection connection, DbTransaction transaction, TenantId tenantId, TransactionMode mode)
    {
        using var command = CreateCommand(connection, transaction, tenantId, mode);
        command.ExecuteNonQuery();
    }

    private static DbCommand CreateCommand(DbConnection connection, DbTransaction transaction, TenantId tenantId, TransactionMode mode)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
#pragma warning disable CA2100 // Constant SQL; the tenant id is a bind parameter.
        command.CommandText = mode == TransactionMode.ReadOnly ? SetReadOnlyAndTenantSql : SetTenantSql;
#pragma warning restore CA2100

        var parameter = command.CreateParameter();
        parameter.ParameterName = "tenant_id";
        parameter.Value = tenantId.Value.ToString();
        command.Parameters.Add(parameter);

        return command;
    }
}
