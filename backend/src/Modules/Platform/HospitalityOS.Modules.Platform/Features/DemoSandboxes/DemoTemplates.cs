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
        await using (var connection = await app.OpenConnectionAsync(cancellationToken).ConfigureAwait(false))
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false))
        {
            cloned = await cloner.CloneAsync(connection, transaction, request, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }

        await using var register = platform.DataSource.CreateCommand(
            """
            INSERT INTO platform.demo_templates (key, template_tenant_id, template_day, time_zone_id, created_at)
            VALUES (@key, @tenant, @day, @zone, @now)
            """);
        register.Parameters.AddWithValue("key", key);
        register.Parameters.AddWithValue("tenant", target.Value);
        register.Parameters.AddWithValue("day", day);
        register.Parameters.AddWithValue("zone", timeZoneId);
        register.Parameters.AddWithValue("now", now);
        await register.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return new DemoTemplateSnapshot(target, day, cloned.Rows, cloned.Elapsed);
    }
}
