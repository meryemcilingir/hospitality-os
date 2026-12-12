using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.IntegrationTests;
using Npgsql;

namespace HospitalityOS.BuildingBlocks.IntegrationTests;

/// <summary>Reads as the application role inside a transaction with <c>app.tenant_id</c> set (RLS applies).</summary>
internal static class TenantSql
{
    public static async Task<T> ScalarAsync<T>(PostgresFixture database, TenantId tenantId, string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(database.AppConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync($"SELECT set_config('app.tenant_id', '{tenantId}', true)", transaction, cancellationToken);
        return await connection.ScalarAsync<T>(sql, transaction, cancellationToken, parameters);
    }
}
