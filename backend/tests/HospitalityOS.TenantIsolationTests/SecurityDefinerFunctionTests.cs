using HospitalityOS.IntegrationTests;
using Npgsql;

namespace HospitalityOS.TenantIsolationTests;

/// <summary>
/// ADR-0014: every <c>SECURITY DEFINER</c> function of the database — today's and any added later — has a fixed, safe
/// <c>search_path</c> and is not executable by <c>PUBLIC</c>.
/// </summary>
public sealed class SecurityDefinerFunctionTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_security_definer_function_has_a_fixed_search_path_and_no_public_execute()
    {
        await using var connection = new NpgsqlConnection(database.SuperuserConnectionString);
        await connection.OpenAsync(Token);

        var definers = await SecurityDefinerCatalog.DefinerFunctionsAsync(connection, null, Token);
        var violations = await SecurityDefinerCatalog.FindViolationsAsync(connection, null, Token);

        // Not vacuous: the audit partition function and the tenant directory (ADR-0013 §9) are definer functions and are covered.
        Assert.Contains("audit.create_monthly_partition(month_start date)", definers);
        Assert.Contains("platform.directory_names(tenant_ids uuid[], all_properties_of uuid[], property_ids uuid[])", definers);
        Assert.Empty(violations);
    }

    [Fact]
    public async Task Catalog_check_reports_unsafe_definer_functions()
    {
        // Rule verification: three broken functions, created by the migration role in a transaction that is rolled back.
        await using var connection = new NpgsqlConnection(database.MigratorConnectionString);
        await connection.OpenAsync(Token);
        await using var transaction = await connection.BeginTransactionAsync(Token);
        await connection.ExecuteAsync(
            """
            CREATE SCHEMA definer_probe;
            CREATE FUNCTION definer_probe.no_path() RETURNS int LANGUAGE sql SECURITY DEFINER AS 'SELECT 1';
            REVOKE EXECUTE ON FUNCTION definer_probe.no_path() FROM PUBLIC;
            CREATE FUNCTION definer_probe.public_path() RETURNS int LANGUAGE sql SECURITY DEFINER SET search_path = public, pg_temp AS 'SELECT 1';
            REVOKE EXECUTE ON FUNCTION definer_probe.public_path() FROM PUBLIC;
            CREATE FUNCTION definer_probe.temp_first() RETURNS int LANGUAGE sql SECURITY DEFINER SET search_path = pg_temp, pg_catalog AS 'SELECT 1';
            CREATE FUNCTION definer_probe.invoker() RETURNS int LANGUAGE sql AS 'SELECT 1';
            """,
            transaction,
            Token);

        var violations = (await SecurityDefinerCatalog.FindViolationsAsync(connection, transaction, Token))
            .Where(violation => violation.StartsWith("definer_probe.", StringComparison.Ordinal))
            .ToList();

        Assert.Equal(
            [
                "definer_probe.no_path(): search_path is not fixed",
                "definer_probe.public_path(): search_path contains $user or public",
                "definer_probe.temp_first(): EXECUTE is granted to PUBLIC",
                "definer_probe.temp_first(): pg_temp is not the last entry of search_path",
            ],
            violations);
        await transaction.RollbackAsync(Token);
    }
}
