using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.BuildingBlocks.Infrastructure.Idempotency.Migrations
{
    /// <inheritdoc />
    internal partial class IdempotencyMaintenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ADR-0014: the maintenance service deletes expired records of every tenant (BYPASSRLS); nothing else.
            migrationBuilder.Sql(
                """
                GRANT USAGE ON SCHEMA idempotency TO hos_platform;
                GRANT SELECT, DELETE ON idempotency.idempotency_records TO hos_platform;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                REVOKE SELECT, DELETE ON idempotency.idempotency_records FROM hos_platform;
                REVOKE USAGE ON SCHEMA idempotency FROM hos_platform;
                """);
        }
    }
}
