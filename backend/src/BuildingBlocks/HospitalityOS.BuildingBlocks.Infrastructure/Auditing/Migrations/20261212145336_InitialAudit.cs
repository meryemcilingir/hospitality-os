using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.BuildingBlocks.Infrastructure.Auditing.Migrations
{
    /// <inheritdoc />
    internal partial class InitialAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "audit");

            // Partitioned by month (security-and-authorization.md §7); EF Core cannot express PARTITION BY, so the table is
            // created with SQL matching the model. The partition key is part of the primary key.
            migrationBuilder.Sql(
                """
                CREATE TABLE audit.audit_logs (
                    id uuid NOT NULL,
                    occurred_at timestamp with time zone NOT NULL,
                    tenant_id uuid NOT NULL,
                    property_id uuid NULL,
                    user_id uuid NULL,
                    impersonator_id uuid NULL,
                    action character varying(32) NOT NULL,
                    entity_type character varying(128) NOT NULL,
                    entity_id character varying(256) NOT NULL,
                    before jsonb NULL,
                    after jsonb NULL,
                    ip character varying(64) NULL,
                    user_agent character varying(512) NULL,
                    correlation_id character varying(64) NULL,
                    CONSTRAINT pk_audit_logs PRIMARY KEY (id, occurred_at)
                ) PARTITION BY RANGE (occurred_at);
                """);

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_tenant_id_entity_type_entity_id",
                schema: "audit",
                table: "audit_logs",
                columns: new[] { "tenant_id", "entity_type", "entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_tenant_id_occurred_at",
                schema: "audit",
                table: "audit_logs",
                columns: new[] { "tenant_id", "occurred_at" });

            // T2 on the parent (queries through audit.audit_logs) and on every partition (direct access uses the
            // partition's own policies). Append-only: the application role may insert and read, never change or delete.
            migrationBuilder.EnableTenantRowLevelSecurity("audit_logs", "audit");
            migrationBuilder.Sql("REVOKE UPDATE, DELETE ON audit.audit_logs FROM hos_app;");
            migrationBuilder.Sql(
                """
                CREATE FUNCTION audit.secure_partition(partition_name text) RETURNS void
                LANGUAGE plpgsql AS $$
                BEGIN
                    EXECUTE format('ALTER TABLE audit.%I ENABLE ROW LEVEL SECURITY', partition_name);
                    EXECUTE format('ALTER TABLE audit.%I FORCE ROW LEVEL SECURITY', partition_name);
                    IF NOT EXISTS (SELECT 1 FROM pg_policies
                                   WHERE schemaname = 'audit' AND tablename = partition_name AND policyname = 'tenant_isolation') THEN
                        EXECUTE format(
                            'CREATE POLICY tenant_isolation ON audit.%I '
                            'USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid) '
                            'WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid)',
                            partition_name);
                    END IF;
                    EXECUTE format('REVOKE UPDATE, DELETE ON audit.%I FROM hos_app', partition_name);
                END $$;

                -- Creates (idempotently) the partition for the month of month_start and secures it. Run by the migration
                -- role ahead of time (maintenance step, see roadmap); rows of months without a partition go to the default.
                CREATE FUNCTION audit.create_monthly_partition(month_start date) RETURNS void
                LANGUAGE plpgsql AS $$
                DECLARE
                    first_day date := date_trunc('month', month_start)::date;
                    partition_name text := format('audit_logs_%s', to_char(first_day, 'YYYY_MM'));
                BEGIN
                    EXECUTE format('CREATE TABLE IF NOT EXISTS audit.%I PARTITION OF audit.audit_logs FOR VALUES FROM (%L) TO (%L)',
                                   partition_name, first_day, (first_day + interval '1 month')::date);
                    PERFORM audit.secure_partition(partition_name);
                END $$;

                REVOKE EXECUTE ON FUNCTION audit.secure_partition(text) FROM PUBLIC;
                REVOKE EXECUTE ON FUNCTION audit.create_monthly_partition(date) FROM PUBLIC;

                CREATE TABLE audit.audit_logs_default PARTITION OF audit.audit_logs DEFAULT;
                SELECT audit.secure_partition('audit_logs_default');
                SELECT audit.create_monthly_partition(month::date)
                FROM generate_series(date '2026-12-01', date '2027-12-01', interval '1 month') AS month;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS audit.create_monthly_partition(date); DROP FUNCTION IF EXISTS audit.secure_partition(text);");
            migrationBuilder.DropTable(
                name: "audit_logs",
                schema: "audit");
        }
    }
}
