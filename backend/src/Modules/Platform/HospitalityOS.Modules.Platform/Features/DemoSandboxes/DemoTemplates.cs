using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Platform.Contracts;
using HospitalityOS.Modules.Platform.Infrastructure.Cloning;
using Npgsql;

namespace HospitalityOS.Modules.Platform.Features.DemoSandboxes;

/// <summary>
/// <see cref="IDemoTemplates"/>: the template tenant is a clone of the seeded hotel with unchanged dates, made a demo
/// tenant (never expires); its registry row protects it from <c>platform.delete_demo_tenant</c>.
/// </summary>
internal sealed class DemoTemplates(NpgsqlDataSource app, PlatformDataSource platform, TenantCloner cloner, IClock clock) : IDemoTemplates
{
    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken)
    {
        await using var command = platform.DataSource.CreateCommand("SELECT EXISTS (SELECT 1 FROM platform.demo_templates WHERE key = @key)");
        command.Parameters.AddWithValue("key", key);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;
    }

    public async Task<DemoTemplateSnapshot?> SnapshotAsync(string key, TenantId source, string timeZoneId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (await ExistsAsync(key, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var now = clock.UtcNow;
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId)).DateTime);
        var request = new TenantCloneRequest(source.Value, TenantCloner.NewPrefix(), 0, null);
        var target = new TenantId(request.TargetTenantId);
        ClonedTenant cloned;
        string signature;
        await using (var connection = await app.OpenConnectionAsync(cancellationToken).ConfigureAwait(false))
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false))
        {
            cloned = await cloner.CloneAsync(connection, transaction, request, cancellationToken).ConfigureAwait(false);
            signature = await cloner.StageTemplateAsync(connection, transaction, key, target.Value, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }

        await using var register = platform.DataSource.CreateCommand(
            """
            INSERT INTO platform.demo_templates (key, template_tenant_id, template_day, time_zone_id, created_at, staged_signature)
            VALUES (@key, @tenant, @day, @zone, @now, @signature)
            """);
        register.Parameters.AddWithValue("signature", signature);
        register.Parameters.AddWithValue("key", key);
        register.Parameters.AddWithValue("tenant", target.Value);
        register.Parameters.AddWithValue("day", day);
        register.Parameters.AddWithValue("zone", timeZoneId);
        register.Parameters.AddWithValue("now", now);
        await register.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return new DemoTemplateSnapshot(target, day, cloned.Rows, cloned.Elapsed);
    }

    /// <summary>
    /// Stages every template again whose staged rows no longer fit the tables (a migration changed the catalog since);
    /// until then sandboxes stage the template themselves. Returns the keys that were staged again.
    /// </summary>
    public async Task<IReadOnlyList<string>> RestageOutdatedAsync(CancellationToken cancellationToken)
    {
        var restaged = new List<string>();
        await using var connection = await app.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var signature = await cloner.SignatureAsync(connection, null, cancellationToken).ConfigureAwait(false);
        var outdated = new List<(string Key, Guid Tenant)>();
        await using (var list = platform.DataSource.CreateCommand(
            "SELECT key, template_tenant_id FROM platform.demo_templates WHERE staged_signature IS DISTINCT FROM @signature"))
        {
            list.Parameters.AddWithValue("signature", signature);
            await using var reader = await list.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                outdated.Add((reader.GetString(0), reader.GetGuid(1)));
            }
        }

        foreach (var (key, tenant) in outdated)
        {
            await using (var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false))
            {
                await cloner.StageTemplateAsync(connection, transaction, key, tenant, cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            await using var update = platform.DataSource.CreateCommand("UPDATE platform.demo_templates SET staged_signature = @signature WHERE key = @key");
            update.Parameters.AddWithValue("signature", signature);
            update.Parameters.AddWithValue("key", key);
            await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            restaged.Add(key);
        }

        return restaged;
    }
}
