using Microsoft.EntityFrameworkCore.Migrations;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Migration helper for tenant isolation in the database (rule T2, ADR-0002, ADR-0012). Call it in the migration that
/// creates a tenant-scoped table; the migration test fails for every <c>tenant_id</c> table without forced RLS.
/// </summary>
public static class RowLevelSecurityMigrationExtensions
{
    public const string PolicyName = "tenant_isolation";

    /// <summary>The additional read-only policy of user-owned tenant tables (ADR-0013).</summary>
    public const string OwnRowsReadPolicyName = "own_rows_read";

    /// <summary>
    /// <c>ENABLE</c> + <c>FORCE ROW LEVEL SECURITY</c> and the policy <c>tenant_isolation</c> for reads and writes.
    /// </summary>
    /// <param name="migrationBuilder">The migration being built.</param>
    /// <param name="table">Table name (snake_case, as created by the migration).</param>
    /// <param name="schema">The module schema.</param>
    /// <param name="tenantColumn">
    /// The column holding the tenant id: <c>tenant_id</c> for tenant-scoped rows, <c>id</c> for the tenant registry itself.
    /// </param>
    /// <remarks>
    /// <para><c>FORCE</c> makes the policy apply to the table owner (<c>hos_migrator</c>) too; without it only
    /// non-owners are filtered.</para>
    /// <para><c>current_setting(…, true)</c> returns <c>NULL</c> when the setting was never defined and an empty string
    /// once a transaction-local value has ended on that connection; <c>NULLIF</c> maps both to <c>NULL</c>, so the
    /// predicate is never true without a tenant (fail closed) and never fails with "invalid input syntax for type uuid"
    /// on a pooled connection.</para>
    /// </remarks>
    public static void EnableTenantRowLevelSecurity(
        this MigrationBuilder migrationBuilder,
        string table,
        string schema,
        string tenantColumn = "tenant_id")
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        var qualified = Qualify(schema, table);
        var predicate = $"{Quote(tenantColumn)} = NULLIF(current_setting('{TenantSessionVariable.Name}', true), '')::uuid";

        migrationBuilder.Sql($"ALTER TABLE {qualified} ENABLE ROW LEVEL SECURITY;");
        migrationBuilder.Sql($"ALTER TABLE {qualified} FORCE ROW LEVEL SECURITY;");
        migrationBuilder.Sql($"CREATE POLICY {PolicyName} ON {qualified} USING ({predicate}) WITH CHECK ({predicate});");
    }

    /// <summary>
    /// Adds the permissive policy <c>own_rows_read</c> (<c>FOR SELECT</c>) to a tenant table whose rows belong to a user
    /// (memberships, role assignments): a tenant-less unit of work that has verified the user (<c>app.user_id</c>) can
    /// read that user's rows in every tenant — and nothing else. Writes still need <c>tenant_isolation</c>, so a
    /// tenant-less caller can neither insert, update nor delete them (ADR-0013). Call after
    /// <see cref="EnableTenantRowLevelSecurity"/>.
    /// </summary>
    public static void EnableOwnRowsRead(this MigrationBuilder migrationBuilder, string table, string schema, string userColumn = "user_id")
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        var qualified = Qualify(schema, table);
        var predicate = $"{Quote(userColumn)} = NULLIF(current_setting('{UserSessionVariable.Name}', true), '')::uuid";

        migrationBuilder.Sql($"CREATE POLICY {OwnRowsReadPolicyName} ON {qualified} FOR SELECT USING ({predicate});");
    }

    /// <summary>Reverts <see cref="EnableOwnRowsRead"/> (for <c>Down</c> migrations).</summary>
    public static void DisableOwnRowsRead(this MigrationBuilder migrationBuilder, string table, string schema)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        migrationBuilder.Sql($"DROP POLICY IF EXISTS {OwnRowsReadPolicyName} ON {Qualify(schema, table)};");
    }

    /// <summary>Reverts <see cref="EnableTenantRowLevelSecurity"/> (for <c>Down</c> migrations).</summary>
    public static void DisableTenantRowLevelSecurity(this MigrationBuilder migrationBuilder, string table, string schema)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        var qualified = Qualify(schema, table);

        migrationBuilder.Sql($"DROP POLICY IF EXISTS {PolicyName} ON {qualified};");
        migrationBuilder.Sql($"ALTER TABLE {qualified} NO FORCE ROW LEVEL SECURITY;");
        migrationBuilder.Sql($"ALTER TABLE {qualified} DISABLE ROW LEVEL SECURITY;");
    }

    private static string Qualify(string schema, string table) => $"{Quote(schema)}.{Quote(table)}";

    private static string Quote(string identifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        return $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
