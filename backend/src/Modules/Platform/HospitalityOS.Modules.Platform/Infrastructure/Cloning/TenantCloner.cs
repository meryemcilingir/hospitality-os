using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Npgsql;
using NpgsqlTypes;

namespace HospitalityOS.Modules.Platform.Infrastructure.Cloning;

/// <summary>
/// What to clone: a source tenant into the tenant <see cref="TenantCloner.TargetId"/> gives for <paramref name="Prefix"/>,
/// with its dates moved by <paramref name="Days"/>.
/// </summary>
internal sealed record TenantCloneRequest(Guid SourceTenantId, string Prefix, int Days, DateTimeOffset? DemoExpiresAt, string? Name = null)
{
    public Guid TargetTenantId => TenantCloner.TargetId(SourceTenantId, Prefix);
}

/// <summary>The new tenant as it was written.</summary>
internal sealed record ClonedTenant(Guid Id, string Name, string? AccentLight, string? AccentDark, long Rows, TimeSpan Elapsed);

/// <summary>
/// Copies every row of one tenant into a new demo tenant with set-based SQL (ADR-0006, ADR-0018): no entity is loaded.
/// <list type="number">
/// <item>In the <b>source</b> tenant's RLS context, every table of <see cref="CloneCatalog"/> is staged in its row-type
/// text form (<c>platform.tenant_clone_rows</c>).</item>
/// <item>In the <b>target</b> tenant's RLS context, every table is filled from the staged rows in foreign-key order.</item>
/// <item>The staging rows are deleted before the transaction ends, so no other session ever sees them.</item>
/// </list>
/// <b>Ids</b>: every uuid — keys, references, ids inside text and JSON — gets the clone's random 8-hex prefix in place of
/// its first 8 hex digits. The mapping needs no lookup table (the same id maps the same way in every table and inside
/// every text), keeps ids unique within the clone (the other 96 bits are unchanged) and gives each clone its own ids
/// (prefixes are random). <b>Dates</b>: dates and instants move by the day shift, ISO dates inside text and JSON too
/// (<c>platform.clone_dates</c>). A few columns are rewritten (<see cref="Rewrites"/>).
/// <para>Runs as the application role <c>hos_app</c> on the caller's transaction: RLS reads only the source tenant, and
/// its WITH CHECK refuses any row the clone would write into a tenant other than the target.</para>
/// </summary>
internal sealed class TenantCloner
{
    /// <summary>The first 8 hex digits of a uuid at the start of a word (<c>\m</c>: not inside a longer word).</summary>
    private const string IdPrefixPattern = @"\m[0-9a-f]{8}(-[0-9a-f]{4}-[0-9a-f]{4}-)";

    private const string DatePattern = "[0-9]{4}-[0-9]{2}-[0-9]{2}";

    /// <summary>
    /// Columns that are not copied as they are: the tenant becomes a demo tenant; users become new users (their e-mail
    /// gets a tag of the clone, they have no password — the demo signs them in through the role switch); room QR codes
    /// are globally unique.
    /// </summary>
    public static readonly IReadOnlyDictionary<(string Table, string Column), string> Rewrites = new Dictionary<(string, string), string>
    {
        [(CloneCatalog.TenantsTable, "is_demo")] = "true",
        [(CloneCatalog.TenantsTable, "demo_expires_at")] = "@expires",
        [(CloneCatalog.TenantsTable, "name")] = "coalesce(@name, x.name)",
        [(CloneCatalog.TenantsTable, "status")] = "'Active'",
        [(CloneCatalog.UsersTable, "email")] = "regexp_replace(x.email, '(\\+[^@]*)?@', '+demo' || @prefix || '@')",
        [(CloneCatalog.UsersTable, "normalized_email")] = "upper(regexp_replace(x.normalized_email, '(\\+[^@]*)?@', '+demo' || @prefix || '@'))",
        [(CloneCatalog.UsersTable, "password_hash")] = "NULL",
        [(CloneCatalog.UsersTable, "failed_login_count")] = "0",
        [(CloneCatalog.UsersTable, "lockout_ends_at")] = "NULL",
        [(CloneCatalog.UsersTable, "last_login_at")] = "NULL",
        [(CloneCatalog.UsersTable, "is_platform_admin")] = "false",
        [("property.rooms", "static_qr_code")] = "left(md5(@prefix || x.static_qr_code), length(x.static_qr_code))",
    };

    private IReadOnlyList<CloneTable>? _tables;

    /// <summary>A new random clone prefix (8 lower-case hex digits).</summary>
    public static string NewPrefix() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4));

    /// <summary>The id a source id gets in the clone with <paramref name="prefix"/>.</summary>
    public static Guid TargetId(Guid source, string prefix) =>
        Guid.Parse(prefix + source.ToString("D", CultureInfo.InvariantCulture)[8..], CultureInfo.InvariantCulture);

    /// <summary>Clones <paramref name="request"/> on <paramref name="transaction"/>; the caller commits.</summary>
    public async Task<ClonedTenant> CloneAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, TenantCloneRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(request);
        if (request.Prefix.Length != 8 || !request.Prefix.All(character => char.IsAsciiDigit(character) || character is >= 'a' and <= 'f'))
        {
            throw new ArgumentException("The clone prefix must be 8 lower-case hex digits.", nameof(request));
        }

        var watch = Stopwatch.StartNew();

        // The catalog changes only with migrations, which run before the API serves requests.
        var tables = _tables ??= await CloneCatalog.LoadAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        var clone = Guid.CreateVersion7();

        var batch = new NpgsqlBatch(connection, transaction);

        // 1. Source context: stage the rows.
        batch.BatchCommands.Add(Command("SELECT set_config('app.tenant_id', @source::text, true)", request, clone));
        foreach (var table in tables)
        {
            var filter = table.QualifiedName switch
            {
                CloneCatalog.TenantsTable => "x.id = @source",
                CloneCatalog.UsersTable => "x.id IN (SELECT m.user_id FROM identity.memberships m WHERE m.tenant_id = @source)",
                _ => "x.tenant_id = @source",
            };
            batch.BatchCommands.Add(Command(
                $"INSERT INTO platform.tenant_clone_rows (clone_id, table_name, data) SELECT @clone, '{table.QualifiedName}', x::text FROM {table.Sql} x WHERE {filter}",
                request,
                clone));
        }

        // 2. Target context: write every table from the staged rows, parents first; then drop the staging rows.
        batch.BatchCommands.Add(Command("SELECT set_config('app.tenant_id', @target::text, true)", request, clone));
        var firstInsert = batch.BatchCommands.Count;
        foreach (var table in tables)
        {
            batch.BatchCommands.Add(Command(InsertSql(table), request, clone));
        }

        batch.BatchCommands.Add(Command("DELETE FROM platform.tenant_clone_rows WHERE clone_id = @clone", request, clone));

        long rows = 0;
        await using (batch)
        {
            await batch.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            for (var index = firstInsert; index < firstInsert + tables.Count; index++)
            {
                rows += batch.BatchCommands[index].RecordsAffected;
            }
        }

        // The new tenant row, read back in its own context.
        await using var read = new NpgsqlCommand("SELECT name, accent_light, accent_dark FROM platform.tenants WHERE id = @target", connection, transaction);
        read.Parameters.AddWithValue("target", request.TargetTenantId);
        await using var tenant = await read.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await tenant.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException($"The source tenant {request.SourceTenantId} was not found; nothing was cloned.");
        }

        return new ClonedTenant(
            request.TargetTenantId,
            tenant.GetString(0),
            tenant.IsDBNull(1) ? null : tenant.GetString(1),
            tenant.IsDBNull(2) ? null : tenant.GetString(2),
            rows,
            watch.Elapsed);
    }

    private static string InsertSql(CloneTable table)
    {
        var columns = new StringBuilder();
        var values = new StringBuilder();
        foreach (var column in table.Columns)
        {
            if (columns.Length > 0)
            {
                columns.Append(", ");
                values.Append(", ");
            }

            var name = $"\"{column.Name}\"";
            columns.Append(name);
            values.Append(Rewrites.TryGetValue((table.QualifiedName, column.Name), out var rewrite) ? rewrite : column.Kind switch
            {
                CloneColumnKind.Id => $"(@prefix || substr(x.{name}::text, 9))::uuid",
                CloneColumnKind.Date => $"x.{name} + @days",
                CloneColumnKind.Timestamp => $"x.{name} + make_interval(days => @days)",
                CloneColumnKind.Text or CloneColumnKind.Json => TextExpression($"x.{name}", column),
                _ => $"x.{name}",
            });
        }

        return $"""
            INSERT INTO {table.Sql} ({columns})
            SELECT {values}
            FROM platform.tenant_clone_rows r CROSS JOIN LATERAL (SELECT (r.data::{table.Sql}).*) x
            WHERE r.clone_id = @clone AND r.table_name = '{table.QualifiedName}'
            """;
    }

    /// <summary>Ids inside the text get the clone's prefix; dates inside it move (only when it has one and the shift is not zero).</summary>
    private static string TextExpression(string value, CloneColumn column)
    {
        var text = column.Kind == CloneColumnKind.Json ? $"{value}::text" : value;
        var ids = $"regexp_replace({text}, '{IdPrefixPattern}', @prefix || '\\1', 'g')";
        return $"(CASE WHEN @days <> 0 AND {text} ~ '{DatePattern}' THEN platform.clone_dates({ids}, @days) ELSE {ids} END)::{column.Type}";
    }

    private static NpgsqlBatchCommand Command(string sql, TenantCloneRequest request, Guid clone)
    {
        var command = new NpgsqlBatchCommand(sql);
        command.Parameters.AddWithValue("clone", clone);
        command.Parameters.AddWithValue("source", request.SourceTenantId);
        command.Parameters.AddWithValue("target", request.TargetTenantId);
        command.Parameters.AddWithValue("prefix", request.Prefix);
        command.Parameters.AddWithValue("days", request.Days);
        command.Parameters.Add(new NpgsqlParameter("expires", NpgsqlDbType.TimestampTz) { Value = (object?)request.DemoExpiresAt ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("name", NpgsqlDbType.Varchar) { Value = (object?)request.Name ?? DBNull.Value });
        return command;
    }
}
