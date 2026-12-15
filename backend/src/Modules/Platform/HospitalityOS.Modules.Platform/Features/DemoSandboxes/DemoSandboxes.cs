using System.Diagnostics;
using System.Security.Cryptography;
using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Platform.Infrastructure.Cloning;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace HospitalityOS.Modules.Platform.Features.DemoSandboxes;

/// <summary>A registered demo template (<c>platform.demo_templates</c>).</summary>
internal sealed record DemoTemplate(string Key, Guid TenantId, DateOnly TemplateDay, string TimeZoneId, string? StagedSignature = null)
{
    public const string Aurora = "aurora";
    public const string Harbor = "harbor";

    /// <summary>Days from the template day to today at the template's property: the clone's date shift.</summary>
    public int DaysUntil(DateTimeOffset now)
    {
        var local = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId));
        return DateOnly.FromDateTime(local.DateTime).DayNumber - TemplateDay.DayNumber;
    }
}

/// <summary>A sandbox in the registry (<c>platform.demo_sandboxes</c>).</summary>
internal sealed record DemoSandbox(Guid Id, Guid PrimaryTenantId, Guid SiblingTenantId, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

/// <summary>A new sandbox: its secret token (shown once, stored only as a hash) and its two hotels.</summary>
internal sealed record CreatedSandbox(DemoSandbox Sandbox, string Token, ClonedTenant Hotel, ClonedTenant Sibling, TimeSpan Elapsed);

/// <summary>
/// The demo sandbox lifecycle (ADR-0006, ADR-0018). A sandbox is two new demo tenants — the template hotel "Aurora" and
/// its sibling "Harbor City Hotel" for the isolation playground — cloned from the frozen templates with their dates
/// moved to today, plus a registry row with the hash of the visitor's demo token.
/// <list type="bullet">
/// <item>Registry (tenant-less, <c>hos_platform</c>) first, then both clones in one <c>hos_app</c> transaction under
/// RLS; a failed clone removes its registry row again.</item>
/// <item>At most <see cref="DemoOptions.MaxActiveSandboxes"/> active sandboxes: creating one more deletes the oldest.</item>
/// <item>Deleting a sandbox calls <c>platform.delete_demo_tenant</c> for both tenants (refuses non-demo tenants and
/// templates, rule T6), then removes the registry row; the clean-up retries what an interrupted run left.</item>
/// </list>
/// </summary>
internal sealed partial class DemoSandboxes(
    NpgsqlDataSource app,
    PlatformDataSource platform,
    TenantCloner cloner,
    ISecurityEventLog securityEvents,
    IClock clock,
    IOptions<DemoOptions> options,
    ILogger<DemoSandboxes> logger)
{
    /// <summary>Creates a sandbox, or returns <see langword="null"/> when the demo templates do not exist (seed not run).</summary>
    public async Task<CreatedSandbox?> CreateAsync(CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        var templates = await TemplatesAsync(cancellationToken).ConfigureAwait(false);
        if (!templates.TryGetValue(DemoTemplate.Aurora, out var aurora) || !templates.TryGetValue(DemoTemplate.Harbor, out var harbor))
        {
            LogTemplatesMissing(logger);
            return null;
        }

        await EvictOverCapacityAsync(cancellationToken).ConfigureAwait(false);

        var now = clock.UtcNow;
        var (hotelPrefix, siblingPrefix) = (TenantCloner.NewPrefix(), TenantCloner.NewPrefix());
        var sandbox = new DemoSandbox(
            Guid.CreateVersion7(now), TenantCloner.TargetId(aurora.TenantId, hotelPrefix), TenantCloner.TargetId(harbor.TenantId, siblingPrefix), now, now + options.Value.SandboxLifetime);
        var token = RandomNumberGenerator.GetBytes(32);
        await RegisterAsync(sandbox, SHA256.HashData(token), cancellationToken).ConfigureAwait(false);

        // Both hotels at once, each in its own transaction (a tenant clone is all or nothing). If either fails, whatever
        // the other committed is deleted again and the registry row goes; the visitor can simply try again.
        ClonedTenant hotel;
        ClonedTenant sibling;
        // Staged template rows are used while they fit the tables (same catalog signature); otherwise the template tenant is
        // staged again inside the clone, which is slower but always correct.
        var signature = await CurrentSignatureAsync(cancellationToken).ConfigureAwait(false);
        string? Staged(DemoTemplate template) => template.StagedSignature == signature ? template.Key : null;
        var hotelClone = CloneAsync(new TenantCloneRequest(aurora.TenantId, hotelPrefix, aurora.DaysUntil(now), sandbox.ExpiresAt, StagedTemplate: Staged(aurora)), cancellationToken);
        var siblingClone = CloneAsync(new TenantCloneRequest(harbor.TenantId, siblingPrefix, harbor.DaysUntil(now), sandbox.ExpiresAt, StagedTemplate: Staged(harbor)), cancellationToken);
        try
        {
            await Task.WhenAll(hotelClone, siblingClone).ConfigureAwait(false);
            (hotel, sibling) = (hotelClone.Result, siblingClone.Result);
        }
        catch
        {
            await DeleteAsync(sandbox, "failed", CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        await securityEvents.RecordAsync(new SecurityEvent(SecurityEventKinds.DemoSandboxCreated, TenantId: sandbox.PrimaryTenantId), cancellationToken).ConfigureAwait(false);
        LogCreated(logger, sandbox.Id, hotel.Rows + sibling.Rows, watch.ElapsedMilliseconds);
        return new CreatedSandbox(sandbox, Convert.ToBase64String(token).TrimEnd('=').Replace('+', '-').Replace('/', '_'), hotel, sibling, watch.Elapsed);
    }

    private async Task<string> CurrentSignatureAsync(CancellationToken cancellationToken)
    {
        await using var connection = await app.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        return await cloner.SignatureAsync(connection, null, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ClonedTenant> CloneAsync(TenantCloneRequest request, CancellationToken cancellationToken)
    {
        await using var connection = await app.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var cloned = await cloner.CloneAsync(connection, transaction, request, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return cloned;
    }

    /// <summary>The names and accent colours of an open sandbox's two hotels, each read in its own tenant context.</summary>
    public async Task<(ClonedTenant Hotel, ClonedTenant Sibling)> DescribeAsync(Guid hotel, Guid sibling, CancellationToken cancellationToken) =>
        (await DescribeTenantAsync(hotel, cancellationToken).ConfigureAwait(false), await DescribeTenantAsync(sibling, cancellationToken).ConfigureAwait(false));

    private async Task<ClonedTenant> DescribeTenantAsync(Guid tenant, CancellationToken cancellationToken)
    {
        await using var connection = await app.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            "SELECT set_config('app.tenant_id', @t::text, true); SELECT name, accent_light, accent_dark FROM platform.tenants WHERE id = @t;", connection, transaction);
        command.Parameters.AddWithValue("t", tenant);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
        await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        return new ClonedTenant(tenant, reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2), 0, TimeSpan.Zero);
    }

    /// <summary>Deletes every sandbox whose time is up. Returns how many were deleted.</summary>
    public async Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var expired = await ListAsync("WHERE expires_at <= @now ORDER BY expires_at", cancellationToken).ConfigureAwait(false);
        foreach (var sandbox in expired)
        {
            await DeleteAsync(sandbox, "expired", cancellationToken).ConfigureAwait(false);
        }

        return expired.Count;
    }

    /// <summary>Deletes both tenants of <paramref name="sandbox"/>, then its registry row.</summary>
    public async Task DeleteAsync(DemoSandbox sandbox, string reason, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sandbox);
        await using (var connection = await app.OpenConnectionAsync(cancellationToken).ConfigureAwait(false))
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false))
        {
            await using var command = new NpgsqlCommand("SELECT platform.delete_demo_tenant(@primary) + platform.delete_demo_tenant(@sibling)", connection, transaction);
            command.Parameters.AddWithValue("primary", sandbox.PrimaryTenantId);
            command.Parameters.AddWithValue("sibling", sandbox.SiblingTenantId);
            var rows = (long)(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            LogDeleted(logger, sandbox.Id, reason, rows);
        }

        await UnregisterAsync(sandbox.Id, cancellationToken).ConfigureAwait(false);
        await securityEvents.RecordAsync(new SecurityEvent(SecurityEventKinds.DemoSandboxDeleted, Outcome: reason), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The registered templates by key.</summary>
    public async Task<IReadOnlyDictionary<string, DemoTemplate>> TemplatesAsync(CancellationToken cancellationToken)
    {
        await using var command = platform.DataSource.CreateCommand("SELECT key, template_tenant_id, template_day, time_zone_id, staged_signature FROM platform.demo_templates");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var templates = new Dictionary<string, DemoTemplate>(StringComparer.Ordinal);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var template = new DemoTemplate(reader.GetString(0), reader.GetGuid(1), reader.GetFieldValue<DateOnly>(2), reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4));
            templates[template.Key] = template;
        }

        return templates;
    }

    /// <summary>Active sandboxes, oldest first.</summary>
    public Task<IReadOnlyList<DemoSandbox>> ActiveAsync(CancellationToken cancellationToken) =>
        ListAsync("WHERE expires_at > @now ORDER BY created_at, id", cancellationToken);

    private async Task EvictOverCapacityAsync(CancellationToken cancellationToken)
    {
        var active = await ActiveAsync(cancellationToken).ConfigureAwait(false);
        foreach (var oldest in active.Take(Math.Max(0, active.Count - options.Value.MaxActiveSandboxes + 1)))
        {
            await DeleteAsync(oldest, "capacity", cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<IReadOnlyList<DemoSandbox>> ListAsync(string condition, CancellationToken cancellationToken)
    {
        await using var command = platform.DataSource.CreateCommand(
            $"SELECT id, primary_tenant_id, sibling_tenant_id, created_at, expires_at FROM platform.demo_sandboxes {condition}");
        command.Parameters.AddWithValue("now", clock.UtcNow);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var sandboxes = new List<DemoSandbox>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            sandboxes.Add(new DemoSandbox(reader.GetGuid(0), reader.GetGuid(1), reader.GetGuid(2), reader.GetFieldValue<DateTimeOffset>(3), reader.GetFieldValue<DateTimeOffset>(4)));
        }

        return sandboxes;
    }

    private async Task RegisterAsync(DemoSandbox sandbox, byte[] tokenHash, CancellationToken cancellationToken)
    {
        await using var command = platform.DataSource.CreateCommand(
            """
            INSERT INTO platform.demo_sandboxes (id, primary_tenant_id, sibling_tenant_id, token_hash, created_at, expires_at)
            VALUES (@id, @primary, @sibling, @hash, @created, @expires)
            """);
        command.Parameters.AddWithValue("id", sandbox.Id);
        command.Parameters.AddWithValue("primary", sandbox.PrimaryTenantId);
        command.Parameters.AddWithValue("sibling", sandbox.SiblingTenantId);
        command.Parameters.AddWithValue("hash", tokenHash);
        command.Parameters.AddWithValue("created", sandbox.CreatedAt);
        command.Parameters.AddWithValue("expires", sandbox.ExpiresAt);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task UnregisterAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var command = platform.DataSource.CreateCommand("DELETE FROM platform.demo_sandboxes WHERE id = @id");
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo sandbox requested, but the demo templates do not exist (run the seed on an empty database)")]
    private static partial void LogTemplatesMissing(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo sandbox {SandboxId} created: {Rows} rows in {ElapsedMs} ms")]
    private static partial void LogCreated(ILogger logger, Guid sandboxId, long rows, long elapsedMs);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo sandbox {SandboxId} deleted ({Reason}): {Rows} rows")]
    private static partial void LogDeleted(ILogger logger, Guid sandboxId, string reason, long rows);
}
