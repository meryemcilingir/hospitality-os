using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.BuildingBlocks.Infrastructure.Auditing.Migrations
{
    /// <summary>
    /// <c>audit.security_events</c> (task 2.9): security events outside a tenant's unit of work — sign-in, refresh-token
    /// reuse, demo sandboxes. SQL only (written with plain SQL by <see cref="SecurityEventLog"/>, not an EF entity).
    /// Append-only and write-only for the application role: it may insert, never read, change or delete. RLS is forced
    /// like on every table with a tenant id; the policy also admits rows without a tenant when no tenant context is set
    /// (a failed login has none). The platform role reads them (future platform admin screen).
    /// </summary>
    [DbContext(typeof(AuditDbContext))]
    [Migration("20261215150100_SecurityEvents")]
    internal sealed class SecurityEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE TABLE audit.security_events (
                    id uuid NOT NULL,
                    occurred_at timestamp with time zone NOT NULL,
                    kind character varying(64) NOT NULL,
                    outcome character varying(64) NULL,
                    user_id uuid NULL,
                    tenant_id uuid NULL,
                    ip character varying(64) NULL,
                    user_agent character varying(512) NULL,
                    correlation_id character varying(64) NULL,
                    CONSTRAINT pk_security_events PRIMARY KEY (id)
                );
                CREATE INDEX ix_security_events_occurred_at ON audit.security_events (occurred_at);
                CREATE INDEX ix_security_events_user_id ON audit.security_events (user_id) WHERE user_id IS NOT NULL;

                ALTER TABLE audit.security_events ENABLE ROW LEVEL SECURITY;
                ALTER TABLE audit.security_events FORCE ROW LEVEL SECURITY;
                CREATE POLICY tenant_isolation ON audit.security_events
                    USING (tenant_id IS NOT DISTINCT FROM NULLIF(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (tenant_id IS NOT DISTINCT FROM NULLIF(current_setting('app.tenant_id', true), '')::uuid);
                REVOKE SELECT, UPDATE, DELETE, TRUNCATE ON audit.security_events FROM hos_app;
                GRANT SELECT ON audit.security_events TO hos_platform;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE IF EXISTS audit.security_events;");
        }
    }
}
