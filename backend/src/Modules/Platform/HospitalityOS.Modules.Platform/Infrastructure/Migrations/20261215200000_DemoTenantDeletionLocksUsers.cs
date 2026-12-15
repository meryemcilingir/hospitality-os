using HospitalityOS.Modules.Platform.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Platform.Infrastructure.Migrations
{
    /// <summary>
    /// Task 2.10: <c>platform.delete_demo_tenant</c> locks the tenant's users before it deletes anything, so a demo role
    /// switch running at the same moment (which key-share locks its user) either completes first — its session is then
    /// deleted with the tenant — or finds no user and answers 404. Same signature, rights unchanged.
    /// </summary>
    [DbContext(typeof(PlatformDbContext))]
    [Migration("20261215200000_DemoTenantDeletionLocksUsers")]
    internal sealed class DemoTenantDeletionLocksUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION platform.delete_demo_tenant(target uuid) RETURNS bigint
                LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp
                AS $$
                DECLARE
                    tbl record;
                    users uuid[];
                    deleted bigint := 0;
                    affected bigint;
                BEGIN
                    IF target IS NULL THEN
                        RAISE EXCEPTION 'A tenant id is required' USING ERRCODE = 'invalid_parameter_value';
                    END IF;
                    PERFORM set_config('app.tenant_id', target::text, true);
                    IF NOT EXISTS (SELECT 1 FROM platform.tenants t WHERE t.id = target) THEN
                        PERFORM set_config('app.tenant_id', '', true);
                        RETURN 0;
                    END IF;
                    IF NOT EXISTS (SELECT 1 FROM platform.tenants t WHERE t.id = target AND t.is_demo)
                       OR EXISTS (SELECT 1 FROM platform.demo_templates d WHERE d.template_tenant_id = target) THEN
                        PERFORM set_config('app.tenant_id', '', true);
                        RAISE EXCEPTION 'Tenant % is not a demo sandbox tenant', target USING ERRCODE = 'insufficient_privilege';
                    END IF;

                    SELECT coalesce(array_agg(m.user_id), '{}') INTO users FROM identity.memberships m WHERE m.tenant_id = target;
                    -- Lock the tenant's users first: a demo role switch signing one of them in right now (it key-share locks
                    -- the user) finishes before this deletion goes on, and every later one finds no user (task 2.10).
                    PERFORM 1 FROM identity.users u WHERE u.id = ANY (users) FOR UPDATE;

                    FOR tbl IN
                        WITH RECURSIVE tenant_tables AS (
                            SELECT c.oid
                            FROM pg_class c
                            JOIN pg_namespace n ON n.oid = c.relnamespace
                            JOIN pg_attribute a ON a.attrelid = c.oid AND a.attname = 'tenant_id' AND NOT a.attisdropped
                            WHERE c.relkind IN ('r', 'p') AND NOT c.relispartition
                              AND n.nspname NOT IN ('pg_catalog', 'information_schema')
                              AND (n.nspname, c.relname) <> ('audit', 'security_events')
                        ),
                        edges AS (
                            SELECT f.conrelid AS child, f.confrelid AS parent
                            FROM pg_constraint f
                            WHERE f.contype = 'f' AND f.conrelid <> f.confrelid
                              AND f.conrelid IN (SELECT oid FROM tenant_tables) AND f.confrelid IN (SELECT oid FROM tenant_tables)
                        ),
                        depth (oid, level) AS (
                            SELECT oid, 0 FROM tenant_tables
                            UNION ALL
                            SELECT e.parent, d.level + 1 FROM depth d JOIN edges e ON e.child = d.oid WHERE d.level < 32
                        )
                        SELECT n.nspname AS schema_name, c.relname AS table_name, max(d.level) AS level
                        FROM depth d
                        JOIN pg_class c ON c.oid = d.oid
                        JOIN pg_namespace n ON n.oid = c.relnamespace
                        GROUP BY n.nspname, c.relname
                        ORDER BY max(d.level), n.nspname, c.relname
                    LOOP
                        EXECUTE format('DELETE FROM %I.%I WHERE tenant_id = $1', tbl.schema_name, tbl.table_name) USING target;
                        GET DIAGNOSTICS affected = ROW_COUNT;
                        deleted := deleted + affected;
                    END LOOP;

                    DELETE FROM identity.refresh_tokens r WHERE r.session_id IN (SELECT s.id FROM identity.sessions s WHERE s.user_id = ANY (users));
                    DELETE FROM identity.sessions s WHERE s.user_id = ANY (users);
                    DELETE FROM identity.users u WHERE u.id = ANY (users);
                    GET DIAGNOSTICS affected = ROW_COUNT;
                    deleted := deleted + affected;
                    DELETE FROM platform.tenants t WHERE t.id = target;
                    GET DIAGNOSTICS affected = ROW_COUNT;
                    deleted := deleted + affected;

                    PERFORM set_config('app.tenant_id', '', true);
                    RETURN deleted;
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The previous body differs only by the lock; keeping the locking version is harmless.
        }
    }
}
