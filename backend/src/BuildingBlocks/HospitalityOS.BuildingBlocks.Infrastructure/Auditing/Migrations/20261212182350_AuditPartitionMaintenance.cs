using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.BuildingBlocks.Infrastructure.Auditing.Migrations
{
    /// <inheritdoc />
    internal partial class AuditPartitionMaintenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ADR-0014: the maintenance service (hos_platform, no DDL rights) creates partitions ahead of time only through
            // this migration-owned function, which runs with its owner's rights. Fixed search_path: no object lookup can
            // be redirected by the caller.
            migrationBuilder.Sql(
                """
                ALTER FUNCTION audit.create_monthly_partition(date) SECURITY DEFINER SET search_path = pg_catalog, pg_temp;
                ALTER FUNCTION audit.secure_partition(text) SET search_path = pg_catalog, pg_temp;
                GRANT USAGE ON SCHEMA audit TO hos_platform;
                GRANT EXECUTE ON FUNCTION audit.create_monthly_partition(date) TO hos_platform;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                REVOKE EXECUTE ON FUNCTION audit.create_monthly_partition(date) FROM hos_platform;
                REVOKE USAGE ON SCHEMA audit FROM hos_platform;
                ALTER FUNCTION audit.secure_partition(text) RESET search_path;
                ALTER FUNCTION audit.create_monthly_partition(date) SECURITY INVOKER RESET search_path;
                """);
        }
    }
}
