namespace HospitalityOS.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// DDL of the per-module messaging tables (messaging-and-consistency.md §3–§4, ADR-0003), shared by the migration
/// helpers and the tests. Both tables are tenant-scoped with forced RLS (T2). Only the outbox is readable by
/// <c>hos_platform</c> (BYPASSRLS): the processor reads every tenant's messages with it, never their business data; the
/// maintenance service deletes processed rows (ADR-0014).
/// </summary>
public static class MessagingSql
{
    public const string NotificationChannel = "hos_outbox";

    private const string TenantPredicate = "tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid";

    public static string CreateOutbox(string schema)
    {
        var s = Quote(schema);
        return $"""
            CREATE TABLE {s}.outbox_messages (
                id uuid PRIMARY KEY,
                sequence bigint GENERATED ALWAYS AS IDENTITY,
                tenant_id uuid NOT NULL,
                property_id uuid NULL,
                type character varying(128) NOT NULL,
                schema_version integer NOT NULL,
                payload jsonb NOT NULL,
                correlation_id character varying(64) NULL,
                causation_id uuid NULL,
                actor_type character varying(32) NOT NULL,
                actor_id uuid NULL,
                occurred_at timestamp with time zone NOT NULL,
                status character varying(16) NOT NULL,
                attempts integer NOT NULL DEFAULT 0,
                next_attempt_at timestamp with time zone NOT NULL,
                locked_until timestamp with time zone NULL,
                processed_at timestamp with time zone NULL,
                last_error text NULL,
                CONSTRAINT ck_outbox_messages_status CHECK (status IN ('Pending', 'Processing', 'Processed', 'Failed'))
            );
            CREATE UNIQUE INDEX ix_outbox_messages_sequence ON {s}.outbox_messages (sequence);
            CREATE INDEX ix_outbox_messages_tenant_id_sequence ON {s}.outbox_messages (tenant_id, sequence);
            -- Cross-tenant polling index of the processor (the one index that does not start with tenant_id).
            CREATE INDEX ix_outbox_messages_due ON {s}.outbox_messages (next_attempt_at, sequence)
                WHERE status IN ('Pending', 'Processing');
            ALTER TABLE {s}.outbox_messages ENABLE ROW LEVEL SECURITY;
            ALTER TABLE {s}.outbox_messages FORCE ROW LEVEL SECURITY;
            CREATE POLICY tenant_isolation ON {s}.outbox_messages USING ({TenantPredicate}) WITH CHECK ({TenantPredicate});
            GRANT USAGE ON SCHEMA {s} TO hos_platform;
            GRANT SELECT, UPDATE, DELETE ON {s}.outbox_messages TO hos_platform;
            """;
    }

    public static string CreateInbox(string schema)
    {
        var s = Quote(schema);
        return $"""
            CREATE TABLE {s}.inbox_messages (
                event_id uuid NOT NULL,
                consumer character varying(256) NOT NULL,
                tenant_id uuid NOT NULL,
                processed_at timestamp with time zone NOT NULL,
                CONSTRAINT pk_inbox_messages PRIMARY KEY (event_id, consumer)
            );
            CREATE INDEX ix_inbox_messages_tenant_id_processed_at ON {s}.inbox_messages (tenant_id, processed_at);
            ALTER TABLE {s}.inbox_messages ENABLE ROW LEVEL SECURITY;
            ALTER TABLE {s}.inbox_messages FORCE ROW LEVEL SECURITY;
            CREATE POLICY tenant_isolation ON {s}.inbox_messages USING ({TenantPredicate}) WITH CHECK ({TenantPredicate});
            """;
    }

    public static string DropOutbox(string schema) => $"DROP TABLE IF EXISTS {Quote(schema)}.outbox_messages;";

    public static string DropInbox(string schema) => $"DROP TABLE IF EXISTS {Quote(schema)}.inbox_messages;";

    internal static string Quote(string identifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        return $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
