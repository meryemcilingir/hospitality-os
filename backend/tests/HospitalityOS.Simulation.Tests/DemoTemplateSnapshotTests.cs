using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using HospitalityOS.IntegrationTests;
using HospitalityOS.Modules.Platform.Contracts;
using HospitalityOS.Simulation.DemoTemplate;
using Microsoft.Extensions.DependencyInjection;
using static HospitalityOS.Simulation.Tests.DemoTemplateSeedTests;

namespace HospitalityOS.Simulation.Tests;

/// <summary>
/// The hosted demo's template snapshot (deploy/demo/demo-templates.json.gz, task 2.15): written by the seed test on
/// request (<see cref="UpdateVariable"/>), loaded by the <c>seed-templates</c> step. The demo runs for months on one
/// frozen day: the dates are not moved when the snapshot is loaded, but in every sandbox — <c>DemoSandboxes.CreateAsync</c>
/// shifts by <c>DemoTemplate.DaysUntil(now)</c> (today at the template's property − template day), and
/// <c>TenantCloner</c> moves every date, instant and ISO date inside text and JSON by it (<c>platform.clone_dates</c>).
/// </summary>
public sealed partial class DemoTemplateSnapshotTests(SimulationDatabase database)
{
    public const string UpdateVariable = "HOS_UPDATE_DEMO_TEMPLATES";

    private const int DaysLater = 90;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Snapshot_loaded_and_cloned_90_days_after_its_template_day_shows_the_seed_day_picture_on_today()
    {
        var empty = await database.CreateEmptyDatabaseAsync(Token);
        var realTime = new ShiftableTimeProvider();
        var clock = new VirtualClock(realTime);
        await using var api = new ApiFactory(
            database,
            migrateOnStartup: true,
            configureServices: services => services.AddVirtualClock(clock),
            settings: new Dictionary<string, string>
            {
                ["ConnectionStrings:Database"] = empty.App,
                ["ConnectionStrings:Migrations"] = empty.Migrator,
                ["ConnectionStrings:Platform"] = empty.Platform,
            });
        await api.StartAsync();

        await using (var scope = api.Services.CreateAsyncScope())
        await using (var file = File.OpenRead(SnapshotPath()))
        {
            var loaded = await scope.ServiceProvider.GetRequiredService<IDemoTemplates>().ImportAsync(file, Token);
            Assert.Equal([AuroraTemplate.TemplateKey, HarborTemplate.TemplateKey], loaded.Order(StringComparer.Ordinal));
        }

        // Aurora's template day + 90, mid-afternoon at the hotel: the picture of the design brief (14:52) is in the past.
        var templateDay = await SqlHelpers.ScalarAsync<DateOnly>(empty.Superuser, "SELECT template_day FROM platform.demo_templates WHERE key = 'aurora'", Token);
        var today = templateDay.AddDays(DaysLater);
        realTime.Shift(AuroraTemplate.At(today, new TimeOnly(15, 0)) - realTime.GetUtcNow());
        Assert.Equal(today, AuroraTemplate.LocalDate(clock.UtcNow));

        using var visitor = api.CreateHttpsClient();
        var created = await visitor.PostJsonAsync("/api/demo/sandboxes", new { }, Token);
        Assert.Equal(System.Net.HttpStatusCode.Created, created.Status);
        var tenant = created.Body.GetProperty("hotel").GetProperty("tenantId").GetGuid();
        using var reception = await ReceptionistAsync(api, clock, empty, tenant);

        // The board looks like the seed day ("day 30" of the history), on today's date.
        var board = await BoardAsync(reception);
        Assert.Equal(today, board.BusinessDate);
        AssertDesignBriefPicture(Picture(board.Rooms));

        // Arrivals: eight today, none left in the past.
        var arrivals = (await reception.GetJsonAsync($"/api/reservations?arrivalFrom={today:yyyy-MM-dd}&arrivalTo={today:yyyy-MM-dd}&status=Confirmed", Token)).Body.EnumerateArray().ToList();
        Assert.Equal(8, arrivals.Count);
        var overdue = (await reception.GetJsonAsync($"/api/reservations?arrivalFrom={today.AddDays(-60):yyyy-MM-dd}&arrivalTo={today.AddDays(-1):yyyy-MM-dd}&status=Confirmed", Token)).Body;
        Assert.Equal(0, overdue.GetArrayLength());

        // Tomorrow's conflict is still tomorrow.
        var tomorrow = today.AddDays(1);
        Assert.Contains(
            (await reception.GetJsonAsync($"/api/reservations?arrivalFrom={tomorrow:yyyy-MM-dd}&arrivalTo={tomorrow:yyyy-MM-dd}", Token)).Body.EnumerateArray(),
            reservation => reservation.GetProperty("booker").GetProperty("lastName").GetString() == "Price"
                           && reservation.GetProperty("lines")[0].GetProperty("rooms")[0].GetProperty("blockedBy").GetString() == "OutOfOrder");

        // Stays, tasks, folios and audit moved together: nobody in house is past departure, no open cleaning task belongs
        // to an earlier day, every folio posting and audited day lies in the 30 days up to today.
        var stays = (await reception.GetJsonAsync("/api/stays", Token)).Body.EnumerateArray().ToList();
        Assert.NotEmpty(stays);
        Assert.All(stays, stay => Assert.True(DateOnly.Parse(stay.GetProperty("expectedDeparture").GetString()!, CultureInfo.InvariantCulture) >= today));
        Assert.Equal(0, await ScalarAsync<long>(empty, "SELECT count(*) FROM housekeeping.cleaning_tasks WHERE tenant_id = @t AND business_date < @d AND status IN ('Open', 'Assigned')", tenant, today));
        Assert.Equal(today, await ScalarAsync<DateOnly>(empty, "SELECT max(business_date) FROM housekeeping.cleaning_tasks WHERE tenant_id = @t", tenant, today));
        Assert.Equal(0, await ScalarAsync<long>(empty, "SELECT count(*) FROM billing.folio_entries WHERE tenant_id = @t AND (business_date > @d OR business_date < @d - 31)", tenant, today));
        Assert.True(await ScalarAsync<long>(empty, "SELECT count(*) FROM billing.folio_entries WHERE tenant_id = @t AND business_date = @d - 1", tenant, today) > 0, "Yesterday's night audit posted no charges.");
    }

    [Fact]
    public void Snapshot_holds_only_synthetic_data()
    {
        var texts = SnapshotRows().Select(row => row.Data).ToList();
        Assert.NotEmpty(texts);

        // E-mail addresses only in reserved test domains (RFC 2606/6761): seeded staff @aurora.test, guests @….test or example.
        var domains = texts.SelectMany(text => EmailPattern().Matches(text)).Select(match => match.Groups[1].Value.ToLowerInvariant()).Distinct().ToList();
        Assert.NotEmpty(domains);
        Assert.All(domains, domain => Assert.True(
            domain.EndsWith(".test", StringComparison.Ordinal) || domain.EndsWith(".example", StringComparison.Ordinal) || domain is "example.com" or "example.org" or "example.net",
            $"E-mail domain '{domain}' is not a reserved test domain."));

        // No password hashes (ASP.NET Core Identity v3 hashes start with AQAAAA…), no digit run that is a valid card number, and IP
        // addresses only from loopback or private ranges (the seed ran on a local stack).
        Assert.DoesNotContain(texts, text => text.Contains("AQAAAA", StringComparison.Ordinal));
        Assert.DoesNotContain(texts, text => CardNumberPattern().Matches(text).Any(match => PassesLuhn(match.Value)));
        var addresses = texts.SelectMany(text => Ipv4Pattern().Matches(text)).Select(match => match.Value).Distinct().ToList();
        Assert.All(addresses, address => Assert.True(
            address.StartsWith("127.", StringComparison.Ordinal) || address.StartsWith("10.", StringComparison.Ordinal) || address.StartsWith("192.168.", StringComparison.Ordinal)
            || Regex.IsMatch(address, @"^172\.(1[6-9]|2[0-9]|3[01])\.") || address == "0.0.0.0",
            $"IP address {address} is not loopback or private."));
    }

    /// <summary>Writes the snapshot of the templates the seed just froze (called by the seed test on request).</summary>
    internal static async Task ExportAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var path = SnapshotPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var scope = services.CreateAsyncScope();
        await using var file = File.Create(path);
        await scope.ServiceProvider.GetRequiredService<IDemoTemplates>().ExportAsync(file, cancellationToken);
    }

    internal static string SnapshotPath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "backend")) && Directory.Exists(Path.Combine(directory.FullName, "deploy")))
            {
                return Path.Combine(directory.FullName, "deploy", "demo", "demo-templates.json.gz");
            }
        }

        throw new InvalidOperationException("Repository root (deploy/ and backend/) not found above the test output folder.");
    }

    private static List<(string Table, string Data)> SnapshotRows()
    {
        using var file = File.OpenRead(SnapshotPath());
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var snapshot = JsonDocument.Parse(gzip);
        return [.. snapshot.RootElement.GetProperty("templates").EnumerateArray()
            .SelectMany(template => template.GetProperty("rows").EnumerateArray())
            .Select(row => (row[0].GetString()!, row[1].GetString()!))];
    }

    private static async Task<HttpClient> ReceptionistAsync(ApiFactory api, VirtualClock clock, EmptyDatabase target, Guid tenant)
    {
        var user = await SqlHelpers.ScalarAsync<Guid>(
            target.Superuser,
            "SELECT u.id FROM identity.users u JOIN identity.memberships m ON m.user_id = u.id WHERE m.tenant_id = @t AND u.email LIKE 'reception+%'",
            Token,
            ("t", tenant));
        var property = await SqlHelpers.ScalarAsync<Guid>(
            target.Superuser, "SELECT id FROM platform.properties WHERE tenant_id = @t AND name = 'Aurora Boutique Hotel'", Token, ("t", tenant));
        return api.CreateHttpsClient().WithBearer(TestTokens.IssueAt(
            api,
            clock.UtcNow,
            (HospitalityOS.BuildingBlocks.Infrastructure.Security.AuthClaimTypes.Subject, user.ToString()),
            (HospitalityOS.BuildingBlocks.Infrastructure.Tenancy.TenantClaimTypes.TenantId, tenant.ToString()),
            (HospitalityOS.BuildingBlocks.Infrastructure.Tenancy.TenantClaimTypes.PropertyId, property.ToString())));
    }

    /// <summary>The checksum of payment card numbers: a long digit run that fails it is an id or a timestamp, not a card.</summary>
    private static bool PassesLuhn(string digits)
    {
        var sum = 0;
        for (var index = 0; index < digits.Length; index++)
        {
            var digit = digits[digits.Length - 1 - index] - '0';
            if (index % 2 == 1)
            {
                digit = digit * 2 > 9 ? (digit * 2) - 9 : digit * 2;
            }

            sum += digit;
        }

        return sum % 10 == 0;
    }

    private static Task<T> ScalarAsync<T>(EmptyDatabase target, string sql, Guid tenant, DateOnly day) =>
        SqlHelpers.ScalarAsync<T>(target.Superuser, sql, Token, ("t", tenant), ("d", day));

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@([A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)+)", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();

    // A standalone digit run: not part of a hex id or a word (correlation ids like 95255980964742fe… are hex).
    [GeneratedRegex(@"(?<![0-9A-Za-z-])[0-9]{13,19}(?![0-9A-Za-z])", RegexOptions.CultureInvariant)]
    private static partial Regex CardNumberPattern();

    [GeneratedRegex(@"(?<![0-9.])(?:[0-9]{1,3}\.){3}[0-9]{1,3}(?![0-9.])", RegexOptions.CultureInvariant)]
    private static partial Regex Ipv4Pattern();
}
