using Npgsql;

namespace HospitalityOS.TenantIsolationTests;

/// <summary>
/// Catalog check for every <c>SECURITY DEFINER</c> function outside the system schemas (ADR-0014). Such a function runs
/// with its owner's rights, so it must not resolve names through a search path the caller controls, and must not be
/// executable by everyone. Kept separate from the test so a rule-verification test can prove it fails.
/// </summary>
internal static class SecurityDefinerCatalog
{
    /// <summary>All definer functions as <c>schema.name(args)</c>, to prove the check is not vacuous.</summary>
    public static Task<List<string>> DefinerFunctionsAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, CancellationToken cancellationToken) =>
        ReadAsync(connection, transaction, "SELECT signature FROM definers ORDER BY 1", cancellationToken);

    /// <summary>
    /// One line per violation: no fixed <c>search_path</c>; a path with <c>$user</c> or <c>public</c>; <c>pg_temp</c>
    /// missing or not last (when it is not listed, PostgreSQL searches it first); <c>EXECUTE</c> granted to <c>PUBLIC</c>.
    /// </summary>
    public static Task<List<string>> FindViolationsAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, CancellationToken cancellationToken) =>
        ReadAsync(
            connection,
            transaction,
            """
            SELECT signature || ': ' || problem
            FROM definers,
                 LATERAL (VALUES
                     (CASE WHEN search_path IS NULL THEN 'search_path is not fixed' END),
                     (CASE WHEN search_path ~ '(^|,)\s*("\$user"|\$user|public)\s*(,|$)' THEN 'search_path contains $user or public' END),
                     (CASE WHEN search_path IS NOT NULL AND search_path !~ '(^|,)\s*pg_temp\s*$' THEN 'pg_temp is not the last entry of search_path' END),
                     (CASE WHEN public_execute THEN 'EXECUTE is granted to PUBLIC' END)
                 ) AS checks(problem)
            WHERE problem IS NOT NULL
            ORDER BY 1
            """,
            cancellationToken);

    private static async Task<List<string>> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, string select, CancellationToken cancellationToken)
    {
        // aclexplode(coalesce(proacl, acldefault(...))): a NULL ACL means the default, which grants EXECUTE to PUBLIC.
        var sql = $"""
            WITH definers AS (
                SELECT n.nspname || '.' || p.proname || '(' || pg_get_function_identity_arguments(p.oid) || ')' AS signature,
                       (SELECT substring(setting FROM '^search_path=(.*)$')
                        FROM unnest(coalesce(p.proconfig, '{"{}"}')) AS setting
                        WHERE setting LIKE 'search_path=%') AS search_path,
                       EXISTS (SELECT 1 FROM aclexplode(coalesce(p.proacl, acldefault('f', p.proowner))) AS acl
                               WHERE acl.grantee = 0 AND acl.privilege_type = 'EXECUTE') AS public_execute
                FROM pg_proc p
                JOIN pg_namespace n ON n.oid = p.pronamespace
                WHERE p.prosecdef
                  AND n.nspname NOT IN ('pg_catalog', 'information_schema')
                  AND n.nspname NOT LIKE 'pg\_%'
            )
            {select}
            """;

#pragma warning disable CA2100 // Constant SQL fragments of this class.
        await using var command = new NpgsqlCommand(sql, connection, transaction);
#pragma warning restore CA2100
        var values = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }
}
