using System.IO.Compression;
using System.Text.Json;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Api.Tests;

/// <summary>
/// The hosted demo's template step (task 2.15, deployment.md): <c>dotnet HospitalityOS.Api.dll seed-templates</c> runs as
/// a real process in the Demo environment, after <c>migrate</c>, against an empty database, with the committed snapshot
/// (deploy/demo/demo-templates.json.gz). It loads Aurora and Harbor City Hotel as they were frozen, exits 0, and is a
/// no-op the second time. Outside Demo it does not start.
/// </summary>
public sealed class SeedTemplatesModeTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Seed_templates_mode_loads_both_templates_into_an_empty_demo_database_and_a_second_run_is_a_no_op()
    {
        var empty = await database.CreateEmptyDatabaseAsync(Token);
        var migrate = await ApiProcess.RunAsync(
            "migrate", new Dictionary<string, string> { ["ASPNETCORE_ENVIRONMENT"] = "Production", ["ConnectionStrings__Migrations"] = empty.Migrator }, Token);
        Assert.True(migrate.ExitCode == 0, migrate.Output);

        var first = await SeedTemplatesAsync(empty, "Demo");
        Assert.True(first.ExitCode == 0, $"First run failed (exit {first.ExitCode}):{Environment.NewLine}{first.Output}");
        Assert.Contains("2 demo templates loaded", first.Output, StringComparison.Ordinal);

        var registry = await RegistryAsync(empty);
        Assert.Equal(SnapshotTemplates(), registry.Select(row => (row.Key, row.Day)).ToList());
        var rows = await TemplateRowsAsync(empty);
        Assert.True(rows > 1000, $"Only {rows} rows in the template tenants.");

        var second = await SeedTemplatesAsync(empty, "Demo");
        Assert.True(second.ExitCode == 0, $"Second run failed (exit {second.ExitCode}):{Environment.NewLine}{second.Output}");
        Assert.Contains("0 demo templates loaded", second.Output, StringComparison.Ordinal);
        Assert.Equal(registry, await RegistryAsync(empty));
        Assert.Equal(rows, await TemplateRowsAsync(empty));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    [InlineData("Staging")]
    public async Task Seed_templates_mode_outside_demo_does_not_start(string environment)
    {
        var run = await SeedTemplatesAsync(new EmptyDatabase("unused", database.SuperuserConnectionString, database.MigratorConnectionString, database.AppConnectionString, database.PlatformConnectionString), environment);

        Assert.NotEqual(0, run.ExitCode);
        Assert.Contains("runs only in the Demo environment", run.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("demo templates loaded", run.Output, StringComparison.Ordinal);
    }

    /// <summary>Like the compose service: the app and platform roles, the mounted snapshot; no migrator, no signing key.</summary>
    private static Task<ProcessResult> SeedTemplatesAsync(EmptyDatabase target, string environment) =>
        ApiProcess.RunAsync(
            "seed-templates",
            new Dictionary<string, string>
            {
                ["ASPNETCORE_ENVIRONMENT"] = environment,
                ["ConnectionStrings__Database"] = target.App,
                ["ConnectionStrings__Platform"] = target.Platform,
                ["DemoTemplates__SnapshotPath"] = SnapshotPath(),
            },
            Token);

    private sealed record RegistryRow(string Key, DateOnly Day, Guid Tenant);

    private static async Task<List<RegistryRow>> RegistryAsync(EmptyDatabase target)
    {
        await using var connection = new Npgsql.NpgsqlConnection(target.Superuser);
        await connection.OpenAsync(Token);
        await using var command = new Npgsql.NpgsqlCommand("SELECT key, template_day, template_tenant_id FROM platform.demo_templates ORDER BY key", connection);
        await using var reader = await command.ExecuteReaderAsync(Token);
        var rows = new List<RegistryRow>();
        while (await reader.ReadAsync(Token))
        {
            rows.Add(new RegistryRow(reader.GetString(0), reader.GetFieldValue<DateOnly>(1), reader.GetGuid(2)));
        }

        return rows;
    }

    /// <summary>Rows of the template tenants in a few of the largest tables.</summary>
    private static Task<long> TemplateRowsAsync(EmptyDatabase target) =>
        SqlHelpers.ScalarAsync<long>(
            target.Superuser,
            """
            SELECT (SELECT count(*) FROM reservations.reservations WHERE tenant_id IN (SELECT template_tenant_id FROM platform.demo_templates))
                 + (SELECT count(*) FROM billing.folio_entries WHERE tenant_id IN (SELECT template_tenant_id FROM platform.demo_templates))
                 + (SELECT count(*) FROM housekeeping.cleaning_tasks WHERE tenant_id IN (SELECT template_tenant_id FROM platform.demo_templates))
                 + (SELECT count(*) FROM insights.timeline_entries WHERE tenant_id IN (SELECT template_tenant_id FROM platform.demo_templates))
            """,
            Token);

    /// <summary>(key, template day) of every template in the committed snapshot, by key.</summary>
    private static List<(string Key, DateOnly Day)> SnapshotTemplates()
    {
        using var file = File.OpenRead(SnapshotPath());
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var snapshot = JsonDocument.Parse(gzip);
        return [.. snapshot.RootElement.GetProperty("templates").EnumerateArray()
            .Select(template => (template.GetProperty("key").GetString()!, DateOnly.Parse(template.GetProperty("templateDay").GetString()!, System.Globalization.CultureInfo.InvariantCulture)))
            .OrderBy(template => template.Item1, StringComparer.Ordinal)];
    }

    public static string SnapshotPath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "deploy", "demo", "demo-templates.json.gz");
            if (Directory.Exists(Path.Combine(directory.FullName, "backend")) && Directory.Exists(Path.Combine(directory.FullName, "deploy")))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Repository root (deploy/ and backend/) not found above the test output folder.");
    }
}
