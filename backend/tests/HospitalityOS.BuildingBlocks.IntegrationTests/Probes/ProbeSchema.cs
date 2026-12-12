using HospitalityOS.IntegrationTests;
using Npgsql;

namespace HospitalityOS.BuildingBlocks.IntegrationTests.Probes;

/// <summary>
/// A test-only schema <c>audit_probe</c>, created like a module schema: by the migration role, with forced RLS, so the
/// application role uses it exactly as it uses module tables.
/// </summary>
internal static class ProbeSchema
{
    private static readonly SemaphoreSlim _lock = new(1, 1);
    private static bool _created;

    public static async Task EnsureCreatedAsync(PostgresFixture database, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_created)
            {
                return;
            }

            await using var connection = new NpgsqlConnection(database.MigratorConnectionString);
            await connection.OpenAsync(cancellationToken);
            await connection.ExecuteAsync(
                """
                CREATE SCHEMA audit_probe;
                CREATE TABLE audit_probe.rooms (id uuid PRIMARY KEY, tenant_id uuid NOT NULL, number text NOT NULL, secret text NOT NULL);
                CREATE TABLE audit_probe.charges (id uuid PRIMARY KEY, tenant_id uuid NOT NULL, reference uuid NOT NULL, amount numeric(19,4) NOT NULL);
                ALTER TABLE audit_probe.rooms ENABLE ROW LEVEL SECURITY;
                ALTER TABLE audit_probe.rooms FORCE ROW LEVEL SECURITY;
                CREATE POLICY tenant_isolation ON audit_probe.rooms
                    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
                ALTER TABLE audit_probe.charges ENABLE ROW LEVEL SECURITY;
                ALTER TABLE audit_probe.charges FORCE ROW LEVEL SECURITY;
                CREATE POLICY tenant_isolation ON audit_probe.charges
                    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
                """,
                null,
                cancellationToken);
            _created = true;
        }
        finally
        {
            _lock.Release();
        }
    }
}
