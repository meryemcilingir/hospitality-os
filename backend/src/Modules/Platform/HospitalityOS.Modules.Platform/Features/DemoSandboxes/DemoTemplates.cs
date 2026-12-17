using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Platform.Contracts;
using HospitalityOS.Modules.Platform.Infrastructure.Cloning;
using Npgsql;
using NpgsqlTypes;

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

    // -----------------------------------------------------------------------------------------------------------------
    // Snapshot file for the hosted demo (task 2.15): gzip-compressed JSON.
    //   { "format": 1, "signature": "<catalog signature>",
    //     "templates": [ { "key", "templateTenantId", "templateDay", "timeZoneId", "rows": [ [table, row-type text], … ] } ] }
    // -----------------------------------------------------------------------------------------------------------------

    private const int SnapshotFormat = 1;

    public async Task ExportAsync(Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        await RestageOutdatedAsync(cancellationToken).ConfigureAwait(false);

        var templates = new List<(string Key, Guid Tenant, DateOnly Day, string Zone)>();
        await using (var list = platform.DataSource.CreateCommand("SELECT key, template_tenant_id, template_day, time_zone_id FROM platform.demo_templates ORDER BY key"))
        await using (var reader = await list.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                templates.Add((reader.GetString(0), reader.GetGuid(1), reader.GetFieldValue<DateOnly>(2), reader.GetString(3)));
            }
        }

        await using var connection = await app.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var signature = await cloner.SignatureAsync(connection, null, cancellationToken).ConfigureAwait(false);

        await using var gzip = new GZipStream(destination, CompressionLevel.SmallestSize, leaveOpen: true);
        await using var json = new Utf8JsonWriter(gzip);
        json.WriteStartObject();
        json.WriteNumber("format", SnapshotFormat);
        json.WriteString("signature", signature);
        json.WriteStartArray("templates");
        foreach (var (key, tenant, day, zone) in templates)
        {
            json.WriteStartObject();
            json.WriteString("key", key);
            json.WriteString("templateTenantId", tenant);
            json.WriteString("templateDay", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            json.WriteString("timeZoneId", zone);
            json.WriteStartArray("rows");
            await using var rows = new NpgsqlCommand(
                "SELECT table_name, data FROM platform.demo_template_rows WHERE template_key = @key ORDER BY table_name, data", connection);
            rows.Parameters.AddWithValue("key", key);
            await using var reader = await rows.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                json.WriteStartArray();
                json.WriteStringValue(reader.GetString(0));
                json.WriteStringValue(reader.GetString(1));
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteEndObject();
            await json.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        json.WriteEndArray();
        json.WriteEndObject();
        await json.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<string>> ImportAsync(Stream source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        await using var gzip = new GZipStream(source, CompressionMode.Decompress, leaveOpen: true);
        using var snapshot = await JsonDocument.ParseAsync(gzip, cancellationToken: cancellationToken).ConfigureAwait(false);
        var root = snapshot.RootElement;
        if (root.GetProperty("format").GetInt32() != SnapshotFormat)
        {
            throw new InvalidOperationException($"Unknown demo template snapshot format {root.GetProperty("format")}; expected {SnapshotFormat}.");
        }

        await using var connection = await app.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var signature = await cloner.SignatureAsync(connection, null, cancellationToken).ConfigureAwait(false);
        if (root.GetProperty("signature").GetString() != signature)
        {
            throw new InvalidOperationException(
                "The demo template snapshot was made for another database schema (catalog signature differs); it cannot be loaded. "
                + "Regenerate deploy/demo/demo-templates.json.gz (docs/05-delivery/deployment.md).");
        }

        var loaded = new List<string>();
        foreach (var template in root.GetProperty("templates").EnumerateArray())
        {
            var key = template.GetProperty("key").GetString()!;
            if (await ExistsAsync(key, cancellationToken).ConfigureAwait(false))
            {
                continue;
            }

            var tenant = template.GetProperty("templateTenantId").GetGuid();
            var day = DateOnly.ParseExact(template.GetProperty("templateDay").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var zone = template.GetProperty("timeZoneId").GetString()!;

            await using (var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false))
            {
                await using (var clear = new NpgsqlCommand("DELETE FROM platform.demo_template_rows WHERE template_key = @key", connection, transaction))
                {
                    clear.Parameters.AddWithValue("key", key);
                    await clear.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }

                await using (var import = await connection.BeginBinaryImportAsync(
                    "COPY platform.demo_template_rows (template_key, table_name, data) FROM STDIN (FORMAT BINARY)", cancellationToken).ConfigureAwait(false))
                {
                    foreach (var row in template.GetProperty("rows").EnumerateArray())
                    {
                        await import.StartRowAsync(cancellationToken).ConfigureAwait(false);
                        await import.WriteAsync(key, NpgsqlDbType.Varchar, cancellationToken).ConfigureAwait(false);
                        await import.WriteAsync(row[0].GetString()!, NpgsqlDbType.Text, cancellationToken).ConfigureAwait(false);
                        await import.WriteAsync(row[1].GetString()!, NpgsqlDbType.Text, cancellationToken).ConfigureAwait(false);
                    }

                    await import.CompleteAsync(cancellationToken).ConfigureAwait(false);
                }

                // The template tenant itself, written from its staged rows with its own id prefix and no date shift: the
                // same ids and dates as when it was frozen. An earlier run that stopped before registering left it in place.
                if (!await TenantExistsAsync(connection, transaction, tenant, cancellationToken).ConfigureAwait(false))
                {
                    var prefix = tenant.ToString("D", CultureInfo.InvariantCulture)[..8];
                    await cloner.CloneAsync(connection, transaction, new TenantCloneRequest(tenant, prefix, 0, null, StagedTemplate: key), cancellationToken).ConfigureAwait(false);
                }

                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            await using var register = platform.DataSource.CreateCommand(
                """
                INSERT INTO platform.demo_templates (key, template_tenant_id, template_day, time_zone_id, created_at, staged_signature)
                VALUES (@key, @tenant, @day, @zone, @now, @signature)
                ON CONFLICT (key) DO NOTHING
                """);
            register.Parameters.AddWithValue("key", key);
            register.Parameters.AddWithValue("tenant", tenant);
            register.Parameters.AddWithValue("day", day);
            register.Parameters.AddWithValue("zone", zone);
            register.Parameters.AddWithValue("now", clock.UtcNow);
            register.Parameters.AddWithValue("signature", signature);
            await register.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            loaded.Add(key);
        }

        return loaded;
    }

    private static async Task<bool> TenantExistsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid tenant, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            "SELECT set_config('app.tenant_id', @t::text, true); SELECT EXISTS (SELECT 1 FROM platform.tenants WHERE id = @t); SELECT set_config('app.tenant_id', '', true);",
            connection,
            transaction);
        command.Parameters.AddWithValue("t", tenant);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
        await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        return reader.GetBoolean(0);
    }
}
