using Npgsql;

namespace HospitalityOS.Modules.Platform.Infrastructure.Cloning;

/// <summary>A column of a cloned table and how its value is carried over.</summary>
internal sealed record CloneColumn(string Name, string Type, CloneColumnKind Kind);

internal enum CloneColumnKind
{
    /// <summary>Copied as it is (numbers, booleans, times of day, arrays, codes).</summary>
    Plain,

    /// <summary>A uuid: replaced by the new id when it is one of the clone's ids (keys and every reference to them).</summary>
    Id,

    /// <summary>A calendar date: moved by the clone's day shift.</summary>
    Date,

    /// <summary>An instant: moved by the clone's day shift.</summary>
    Timestamp,

    /// <summary>Text: ids and ISO dates inside are remapped and shifted (<c>platform.clone_text</c>).</summary>
    Text,

    /// <summary>JSON: like <see cref="Text"/>.</summary>
    Json,
}

/// <summary>
/// A table the clone copies: every table with a <c>tenant_id</c>, plus <c>platform.tenants</c> (keyed by the tenant id
/// itself) and <c>identity.users</c> (global; the users of the template's memberships are copied as new users).
/// </summary>
internal sealed record CloneTable(string Schema, string Name, IReadOnlyList<CloneColumn> Columns, string? IdKey)
{
    public string QualifiedName => $"{Schema}.{Name}";

    public string Sql => $"\"{Schema}\".\"{Name}\"";
}

/// <summary>
/// Which tables a tenant clone copies, read from the PostgreSQL catalog (so a new module table is cloned without any
/// list to maintain), in foreign-key order (parents first).
/// </summary>
internal static class CloneCatalog
{
    public const string TenantsTable = "platform.tenants";
    public const string UsersTable = "identity.users";

    /// <summary>
    /// Tables with a tenant id that are not the tenant's state but its history or infrastructure: delivered and pending
    /// messages, idempotency records, the audit trail, sign-in sessions and the clone's own registry and staging tables.
    /// A clone starts without them; <c>platform.delete_demo_tenant</c> still deletes them (the sandbox writes its own).
    /// </summary>
    public static bool IsExcluded(string schema, string table) =>
        table is "outbox_messages" or "inbox_messages" or "__ef_migrations_history"
        || schema is "idempotency" or "audit"
        || (schema == "identity" && table is "sessions" or "refresh_tokens")
        || (schema == "platform" && (table.StartsWith("demo_", StringComparison.Ordinal) || table.StartsWith("tenant_clone_", StringComparison.Ordinal)));

    private const string ColumnsSql = """
        SELECT n.nspname, c.relname, a.attname, format_type(a.atttypid, a.atttypmod), t.typname,
               (SELECT pa.attname
                FROM pg_index pi
                JOIN pg_attribute pa ON pa.attrelid = c.oid AND pa.attnum = pi.indkey[0]
                WHERE pi.indrelid = c.oid AND pi.indisprimary AND pi.indnatts = 1 AND pa.atttypid = 'uuid'::regtype) AS id_key
        FROM pg_class c
        JOIN pg_namespace n ON n.oid = c.relnamespace
        JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum > 0 AND NOT a.attisdropped
                            AND a.attidentity = '' AND a.attgenerated = ''
        JOIN pg_type t ON t.oid = a.atttypid
        WHERE c.relkind IN ('r', 'p') AND NOT c.relispartition
          AND n.nspname NOT IN ('pg_catalog', 'information_schema') AND n.nspname NOT LIKE 'pg_toast%'
          AND (EXISTS (SELECT 1 FROM pg_attribute ta WHERE ta.attrelid = c.oid AND ta.attname = 'tenant_id' AND NOT ta.attisdropped)
               OR n.nspname || '.' || c.relname IN ('platform.tenants', 'identity.users'))
        ORDER BY n.nspname, c.relname, a.attnum
        """;

    private const string ForeignKeysSql = """
        SELECT cn.nspname || '.' || c.relname, pn.nspname || '.' || p.relname
        FROM pg_constraint f
        JOIN pg_class c ON c.oid = f.conrelid JOIN pg_namespace cn ON cn.oid = c.relnamespace
        JOIN pg_class p ON p.oid = f.confrelid JOIN pg_namespace pn ON pn.oid = p.relnamespace
        WHERE f.contype = 'f' AND f.conrelid <> f.confrelid
        """;

    /// <summary>The cloned tables in insert order (every table after the tables it references).</summary>
    public static async Task<IReadOnlyList<CloneTable>> LoadAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, CancellationToken cancellationToken)
    {
        var columns = new Dictionary<string, (string Schema, string Table, string? IdKey, List<CloneColumn> Columns)>(StringComparer.Ordinal);
        await using (var command = new NpgsqlCommand(ColumnsSql, connection, transaction))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var schema = reader.GetString(0);
                var table = reader.GetString(1);
                if (IsExcluded(schema, table))
                {
                    continue;
                }

                var key = $"{schema}.{table}";
                if (!columns.TryGetValue(key, out var entry))
                {
                    entry = (schema, table, reader.IsDBNull(5) ? null : reader.GetString(5), []);
                    columns[key] = entry;
                }

                entry.Columns.Add(new CloneColumn(reader.GetString(2), reader.GetString(3), KindOf(reader.GetString(4))));
            }
        }

        var references = new List<(string Child, string Parent)>();
        await using (var command = new NpgsqlCommand(ForeignKeysSql, connection, transaction))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var (child, parent) = (reader.GetString(0), reader.GetString(1));
                if (columns.ContainsKey(child) && columns.ContainsKey(parent))
                {
                    references.Add((child, parent));
                }
            }
        }

        // Kahn's algorithm, ties by name so the order is stable.
        var pending = columns.Keys.ToHashSet(StringComparer.Ordinal);
        var ordered = new List<CloneTable>();
        while (pending.Count > 0)
        {
            var ready = pending.Where(table => !references.Any(edge => edge.Child == table && pending.Contains(edge.Parent))).Order(StringComparer.Ordinal).ToList();
            if (ready.Count == 0)
            {
                throw new InvalidOperationException($"Foreign keys between the cloned tables form a cycle: {string.Join(", ", pending)}.");
            }

            foreach (var table in ready)
            {
                var entry = columns[table];
                ordered.Add(new CloneTable(entry.Schema, entry.Table, entry.Columns, entry.IdKey));
                pending.Remove(table);
            }
        }

        return ordered;
    }

    private static CloneColumnKind KindOf(string type) => type switch
    {
        "uuid" => CloneColumnKind.Id,
        "date" => CloneColumnKind.Date,
        "timestamptz" or "timestamp" => CloneColumnKind.Timestamp,
        "text" or "varchar" => CloneColumnKind.Text,
        "jsonb" or "json" => CloneColumnKind.Json,
        _ => CloneColumnKind.Plain,
    };
}
