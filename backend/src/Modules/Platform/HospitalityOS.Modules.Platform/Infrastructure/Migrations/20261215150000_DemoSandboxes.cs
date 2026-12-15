using HospitalityOS.Modules.Platform.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Platform.Infrastructure.Migrations
{
    /// <summary>
    /// Demo sandboxes (task 2.9, ADR-0006, ADR-0018). SQL only: the new tables are platform registry tables read and
    /// written with plain SQL, not EF entities, so the model snapshot does not change.
    /// <list type="bullet">
    /// <item>Tenant accent colours (light/dark, <c>#RRGGBB</c>) and the demo expiry on <c>platform.tenants</c>; the
    /// directory function returns the accents for the session response.</item>
    /// <item><c>platform.demo_templates</c> (frozen template tenants) and <c>platform.demo_sandboxes</c> (the visitors'
    /// sandboxes): tenant-less registry tables, no rights for <c>hos_app</c>, read and written by <c>hos_platform</c>.</item>
    /// <item>The staging table of the clone (<c>tenant_clone_rows</c>): filled and emptied inside the clone's own
    /// transaction, so no other session ever sees a row.</item>
    /// <item><c>platform.clone_dates</c>: moves the ISO dates inside text and JSON values by a number of days.</item>
    /// <item><c>platform.delete_demo_tenant</c> (SECURITY DEFINER): deletes every row of one demo sandbox tenant and its
    /// users; refuses any tenant that is not a demo tenant or is a template (rule T6).</item>
    /// </list>
    /// </summary>
    [DbContext(typeof(PlatformDbContext))]
    [Migration("20261215150000_DemoSandboxes")]
    internal sealed class DemoSandboxes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                ALTER TABLE platform.tenants
                    ADD COLUMN accent_light character varying(7) NULL,
                    ADD COLUMN accent_dark character varying(7) NULL,
                    ADD COLUMN demo_expires_at timestamp with time zone NULL,
                    ADD CONSTRAINT ck_tenants_accent_light CHECK (accent_light ~ '^#[0-9A-Fa-f]{6}$'),
                    ADD CONSTRAINT ck_tenants_accent_dark CHECK (accent_dark ~ '^#[0-9A-Fa-f]{6}$'),
                    ADD CONSTRAINT ck_tenants_demo_expiry CHECK (demo_expires_at IS NULL OR is_demo);

                CREATE TABLE platform.demo_templates (
                    key character varying(32) NOT NULL,
                    template_tenant_id uuid NOT NULL,
                    template_day date NOT NULL,
                    time_zone_id character varying(64) NOT NULL,
                    created_at timestamp with time zone NOT NULL,
                    staged_signature character varying(64) NULL,
                    CONSTRAINT pk_demo_templates PRIMARY KEY (key),
                    CONSTRAINT ux_demo_templates_template_tenant_id UNIQUE (template_tenant_id),
                    CONSTRAINT fk_demo_templates_tenants FOREIGN KEY (template_tenant_id) REFERENCES platform.tenants (id)
                );

                CREATE TABLE platform.demo_sandboxes (
                    id uuid NOT NULL,
                    primary_tenant_id uuid NOT NULL,
                    sibling_tenant_id uuid NOT NULL,
                    token_hash bytea NOT NULL,
                    created_at timestamp with time zone NOT NULL,
                    expires_at timestamp with time zone NOT NULL,
                    CONSTRAINT pk_demo_sandboxes PRIMARY KEY (id),
                    CONSTRAINT ux_demo_sandboxes_primary_tenant_id UNIQUE (primary_tenant_id),
                    CONSTRAINT ux_demo_sandboxes_sibling_tenant_id UNIQUE (sibling_tenant_id)
                );
                CREATE INDEX ix_demo_sandboxes_expires_at ON platform.demo_sandboxes (expires_at);

                -- Registry tables: the application role has no rights at all (the default privileges gave it DML).
                REVOKE ALL ON platform.demo_templates, platform.demo_sandboxes FROM hos_app;
                GRANT USAGE ON SCHEMA platform TO hos_platform;
                GRANT SELECT, INSERT, UPDATE ON platform.demo_templates TO hos_platform;
                GRANT SELECT, INSERT, DELETE ON platform.demo_sandboxes TO hos_platform;

                -- Rows of the source tenant in their row-type text form, between the two RLS contexts of a clone.
                CREATE UNLOGGED TABLE platform.tenant_clone_rows (
                    clone_id uuid NOT NULL,
                    table_name text NOT NULL,
                    data text NOT NULL
                );
                CREATE INDEX ix_tenant_clone_rows_clone_id_table_name ON platform.tenant_clone_rows (clone_id, table_name);

                -- The rows of each frozen template, staged once (row-type text): clones read them directly instead of staging
                -- the template tenant every time. Demo data of the templates only; written and read by hos_app.
                CREATE TABLE platform.demo_template_rows (
                    template_key character varying(32) NOT NULL,
                    table_name text NOT NULL,
                    data text NOT NULL
                );
                CREATE INDEX ix_demo_template_rows_template_key_table_name ON platform.demo_template_rows (template_key, table_name);
                REVOKE UPDATE, TRUNCATE ON platform.demo_template_rows FROM hos_app;

                -- Moves every ISO date in a text (also the date part of a timestamp) by `days`, in one pass, so a moved date is
                -- never moved again. A token that looks like a date but is none (2026-02-30) stays as it is.
                CREATE FUNCTION platform.clone_dates(value text, days integer) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE
                AS $$
                    SELECT string_agg(p.part || coalesce(
                               CASE WHEN pg_input_is_valid(t.m[1], 'date') THEN to_char(t.m[1]::date + days, 'YYYY-MM-DD') ELSE t.m[1] END,
                               ''), '' ORDER BY p.n)
                    FROM regexp_split_to_table(value, '(?<![0-9A-Za-z-])[0-9]{4}-[0-9]{2}-[0-9]{2}(?![0-9])') WITH ORDINALITY AS p(part, n)
                    LEFT JOIN regexp_matches(value, '(?<![0-9A-Za-z-])([0-9]{4}-[0-9]{2}-[0-9]{2})(?![0-9])', 'g') WITH ORDINALITY AS t(m, n)
                           ON t.n = p.n
                $$;

                -- Deletes one demo sandbox tenant completely: every table with a tenant_id (children before parents, from the
                -- foreign keys), then the tenant's users (and their sessions), its properties and the tenant itself. Runs as
                -- the owner of the tables (folio entries and audit rows are append-only for hos_app) but under the forced
                -- RLS of every table, inside the target tenant's context. Refuses (T6) any tenant that is not a demo tenant
                -- or is a demo template; a tenant that no longer exists is a no-op, so an interrupted clean-up can retry.
                -- The security event log is kept.
                CREATE FUNCTION platform.delete_demo_tenant(target uuid) RETURNS bigint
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
                REVOKE EXECUTE ON FUNCTION platform.delete_demo_tenant(uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION platform.delete_demo_tenant(uuid) TO hos_app;

                -- The directory also returns the tenant's accent colours (session response, task 2.9). Same rules as before.
                DROP FUNCTION platform.directory_names(uuid[], uuid[], uuid[]);
                CREATE FUNCTION platform.directory_names(tenant_ids uuid[], all_properties_of uuid[], property_ids uuid[])
                RETURNS TABLE (kind text, id uuid, tenant_id uuid, name text, accent_light text, accent_dark text)
                LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp
                AS $$
                DECLARE
                    requested uuid;
                BEGIN
                    IF NULLIF(current_setting('app.user_id', true), '') IS NULL
                       OR NULLIF(current_setting('app.tenant_id', true), '') IS NOT NULL THEN
                        RETURN;
                    END IF;
                    FOR requested IN SELECT DISTINCT t FROM unnest(tenant_ids) AS t WHERE t IS NOT NULL LOOP
                        PERFORM set_config('app.tenant_id', requested::text, true);
                        RETURN QUERY
                            SELECT 'tenant'::text, t.id, t.id, t.name::text, t.accent_light::text, t.accent_dark::text
                            FROM platform.tenants t
                            WHERE t.id = requested AND t.status = 'Active';
                        IF FOUND THEN
                            RETURN QUERY
                                SELECT 'property'::text, p.id, p.tenant_id, p.name::text, NULL::text, NULL::text
                                FROM platform.properties p
                                WHERE p.tenant_id = requested
                                  AND p.status = 'Active'
                                  AND (p.id = ANY (property_ids) OR requested = ANY (all_properties_of));
                        END IF;
                    END LOOP;
                    PERFORM set_config('app.tenant_id', '', true);
                END;
                $$;
                REVOKE EXECUTE ON FUNCTION platform.directory_names(uuid[], uuid[], uuid[]) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION platform.directory_names(uuid[], uuid[], uuid[]) TO hos_app;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP FUNCTION IF EXISTS platform.delete_demo_tenant(uuid);
                DROP FUNCTION IF EXISTS platform.clone_dates(text, integer);
                DROP TABLE IF EXISTS platform.tenant_clone_rows;
                DROP TABLE IF EXISTS platform.demo_template_rows;
                DROP TABLE IF EXISTS platform.demo_sandboxes;
                DROP TABLE IF EXISTS platform.demo_templates;
                ALTER TABLE platform.tenants
                    DROP CONSTRAINT IF EXISTS ck_tenants_demo_expiry,
                    DROP CONSTRAINT IF EXISTS ck_tenants_accent_dark,
                    DROP CONSTRAINT IF EXISTS ck_tenants_accent_light,
                    DROP COLUMN IF EXISTS demo_expires_at,
                    DROP COLUMN IF EXISTS accent_dark,
                    DROP COLUMN IF EXISTS accent_light;
                """);
        }
    }
}
