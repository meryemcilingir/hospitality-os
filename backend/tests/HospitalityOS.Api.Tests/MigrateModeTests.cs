using System.Diagnostics;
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
    private static readonly TimeSpan _processTimeout = TimeSpan.FromMinutes(4);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migrate_mode_migrates_an_empty_database_and_a_second_run_is_a_no_op()
    {
        var name = $"migrate_{Guid.NewGuid():N}";
        await CreateEmptyDatabaseAsync(name);
        var migrator = new NpgsqlConnectionStringBuilder(database.MigratorConnectionString) { Database = name }.ConnectionString;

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

    /// <summary>A new database in the run's container with the grants of 01-roles.sh (the roles already exist).</summary>
    private async Task CreateEmptyDatabaseAsync(string name)
    {
        await using (var server = new NpgsqlConnection(database.SuperuserConnectionString))
        {
            await server.OpenAsync(Token);
            await using var create = new NpgsqlCommand($"""CREATE DATABASE "{name}" """, server);
            await create.ExecuteNonQueryAsync(Token);
        }

        var target = new NpgsqlConnectionStringBuilder(database.SuperuserConnectionString) { Database = name }.ConnectionString;
        await using var connection = new NpgsqlConnection(target);
        await connection.OpenAsync(Token);
        await using var grants = new NpgsqlCommand(
            $"""
            REVOKE ALL ON DATABASE "{name}" FROM PUBLIC;
            GRANT CONNECT, CREATE ON DATABASE "{name}" TO hos_migrator;
            GRANT CONNECT ON DATABASE "{name}" TO hos_app;
            GRANT CONNECT ON DATABASE "{name}" TO hos_platform;
            REVOKE CREATE ON SCHEMA public FROM PUBLIC;
            ALTER DEFAULT PRIVILEGES FOR ROLE hos_migrator GRANT USAGE ON SCHEMAS TO hos_app;
            ALTER DEFAULT PRIVILEGES FOR ROLE hos_migrator GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO hos_app;
            ALTER DEFAULT PRIVILEGES FOR ROLE hos_migrator GRANT USAGE, SELECT ON SEQUENCES TO hos_app;
            """,
            connection);
        await grants.ExecuteNonQueryAsync(Token);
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

    private sealed record ProcessResult(int ExitCode, string Output);

    /// <summary>The API's build output in this test's folder, started like the container does (<c>dotnet HospitalityOS.Api.dll migrate</c>).</summary>
    private static async Task<ProcessResult> RunMigrateAsync(string? migratorConnectionString)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "HospitalityOS.Api.dll"));
        start.ArgumentList.Add("migrate");

        // Production, as on the server, and nothing but the migrator's connection string (no app/platform role, no JWT key).
        foreach (var key in start.Environment.Keys.Where(key => key.StartsWith("ConnectionStrings__", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("ASPNETCORE_", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("DOTNET_ENVIRONMENT", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("Auth__", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("OTEL_", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            start.Environment.Remove(key);
        }

        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        if (migratorConnectionString is not null)
        {
            start.Environment["ConnectionStrings__Migrations"] = migratorConnectionString;
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("The migrate process did not start.");
        var stdout = process.StandardOutput.ReadToEndAsync(Token);
        var stderr = process.StandardError.ReadToEndAsync(Token);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(_processTimeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        return new ProcessResult(process.ExitCode, await stdout + Environment.NewLine + await stderr);
    }
}
