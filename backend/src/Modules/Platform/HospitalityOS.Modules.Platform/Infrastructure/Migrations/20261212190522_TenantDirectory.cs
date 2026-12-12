using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Platform.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class TenantDirectory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ADR-0013 §9: the property picker needs the names of the user's tenants and properties before a tenant is
            // selected. RLS stays untouched (forced, also for the owner, rule T2): this migration-owned function reads
            // each requested tenant *inside that tenant's context* (app.tenant_id set per loop step, reset afterwards),
            // so the tenant_isolation policy itself decides what it sees.
            //  - returns ids and names of active entries for the ids passed in, nothing else;
            //  - answers only inside the verified sign-in unit of work: app.user_id set, app.tenant_id not set;
            //  - fixed search_path and no EXECUTE for PUBLIC (catalog test of every SECURITY DEFINER function).
            // set_config(..., true) is transactional: an error rolls the setting back with the statement's transaction.
            migrationBuilder.Sql(
                """
                CREATE FUNCTION platform.directory_names(tenant_ids uuid[], all_properties_of uuid[], property_ids uuid[])
                RETURNS TABLE (kind text, id uuid, tenant_id uuid, name text)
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
                            SELECT 'tenant'::text, t.id, t.id, t.name::text
                            FROM platform.tenants t
                            WHERE t.id = requested AND t.status = 'Active';

                        IF FOUND THEN
                            RETURN QUERY
                                SELECT 'property'::text, p.id, p.tenant_id, p.name::text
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
                DROP FUNCTION IF EXISTS platform.directory_names(uuid[], uuid[], uuid[]);
                """);
        }
    }
}
