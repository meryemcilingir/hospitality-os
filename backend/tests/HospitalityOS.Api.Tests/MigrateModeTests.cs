using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.IntegrationTests;
using Npgsql;

namespace HospitalityOS.Api.Tests;

/// <summary>
/// The production migration step (task 2.15, deployment.md): <c>dotnet HospitalityOS.Api.dll migrate</c> runs as a real
/// process in the Production environment with nothing but the <c>hos_migrator</c> connection string, against an empty
/// database prepared like <c>deploy/postgres/init/01-roles.sh</c> does. It must migrate, exit 0, and be a no-op the
/// second time; a failure must exit non-zero, so the API (compose <c>service_completed_successfully</c>) never starts.
/// </summary>
public sealed class MigrateModeTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migrate_mode_migrates_an_empty_database_and_a_second_run_is_a_no_op()
    {
        var empty = await database.CreateEmptyDatabaseAsync(Token);
        var migrator = empty.Migrator;
        var name = empty.Name;

        var first = await RunMigrateAsync(migrator);
        Assert.True(first.ExitCode == 0, $"First run failed (exit {first.ExitCode}):{Environment.NewLine}{first.Output}");
        var afterFirst = await SnapshotAsync(name);
        Assert.NotEmpty(afterFirst.MigrationIds);
        Assert.Contains(afterFirst.MigrationIds.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " migrations applied in total", first.Output, StringComparison.Ordinal);

        var second = await RunMigrateAsync(migrator);
        Assert.True(second.ExitCode == 0, $"Second run failed (exit {second.ExitCode}):{Environment.NewLine}{second.Output}");
        Assert.Contains("0 migrations applied in total", second.Output, StringComparison.Ordinal);

        var afterSecond = await SnapshotAsync(name);
        Assert.Equal(afterFirst.MigrationIds, afterSecond.MigrationIds);
        Assert.Equal(afterFirst.Objects, afterSecond.Objects);
    }

    [Fact]
    public async Task Migrate_mode_exits_non_zero_when_the_database_refuses_the_migrator()
    {
        var wrongPassword = new NpgsqlConnectionStringBuilder(database.MigratorConnectionString) { Password = "not-the-password" }.ConnectionString;

        var run = await RunMigrateAsync(wrongPassword);

        Assert.NotEqual(0, run.ExitCode);
    }

    [Fact]
    public async Task Migrate_mode_exits_non_zero_without_the_migrator_connection_string()
    {
        var run = await RunMigrateAsync(migratorConnectionString: null);

        Assert.NotEqual(0, run.ExitCode);
        Assert.Contains("Migrations", run.Output, StringComparison.Ordinal);
    }

    private sealed record Snapshot(List<string> MigrationIds, List<string> Objects);

    /// <summary>Every applied migration (schema + id, the history table's first column) and every relation, function and policy of the database.</summary>
    private async Task<Snapshot> SnapshotAsync(string name)
    {
        var target = new NpgsqlConnectionStringBuilder(database.SuperuserConnectionString) { Database = name }.ConnectionString;
        await using var connection = new NpgsqlConnection(target);
        await connection.OpenAsync(Token);

        var historyTables = await ReadStringsAsync(
            connection,
            $"SELECT quote_ident(schemaname) || '.' || quote_ident(tablename) FROM pg_tables WHERE tablename = '{ModuleDbContextOptions.MigrationsHistoryTable}' ORDER BY 1");
        var migrations = new List<string>();
        foreach (var table in historyTables)
        {
            migrations.AddRange((await ReadStringsAsync(connection, $"SELECT * FROM {table} ORDER BY 1")).Select(id => $"{table}:{id}"));
        }

        var objects = await ReadStringsAsync(
            connection,
            """
            SELECT n.nspname || '.' || c.relname || ':' || c.relkind::text FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname NOT IN ('pg_catalog', 'information_schema') AND n.nspname NOT LIKE 'pg_toast%'
            UNION ALL
            SELECT n.nspname || '.' || p.proname || ':function' FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
            WHERE n.nspname NOT IN ('pg_catalog', 'information_schema')
            UNION ALL
            SELECT schemaname || '.' || tablename || '.' || policyname || ':policy' FROM pg_policies
            ORDER BY 1
            """);
        return new Snapshot(migrations, objects);
    }

    private static async Task<List<string>> ReadStringsAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Token);
        var values = new List<string>();
        while (await reader.ReadAsync(Token))
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    /// <summary>Production, as on the server, and nothing but the migrator's connection string (no app/platform role, no JWT key).</summary>
    private static Task<ProcessResult> RunMigrateAsync(string? migratorConnectionString)
    {
        var environment = new Dictionary<string, string> { ["ASPNETCORE_ENVIRONMENT"] = "Production" };
        if (migratorConnectionString is not null)
        {
            environment["ConnectionStrings__Migrations"] = migratorConnectionString;
        }

        return ApiProcess.RunAsync("migrate", environment, Token);
    }
}
