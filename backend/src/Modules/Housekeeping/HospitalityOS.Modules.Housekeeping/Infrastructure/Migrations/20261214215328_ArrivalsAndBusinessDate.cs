using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Housekeeping.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class ArrivalsAndBusinessDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "business_dates",
                schema: "housekeeping",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_business_dates", x => new { x.tenant_id, x.property_id });
                });

            migrationBuilder.CreateTable(
                name: "expected_arrivals",
                schema: "housekeeping",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_date = table.Column<DateOnly>(type: "date", nullable: false),
                    to_date = table.Column<DateOnly>(type: "date", nullable: false),
                    expected_arrival_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    checked_in = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expected_arrivals", x => new { x.tenant_id, x.line_id });
                });

            migrationBuilder.CreateIndex(
                name: "ix_expected_arrivals_tenant_id_property_id_room_id",
                schema: "housekeeping",
                table: "expected_arrivals",
                columns: new[] { "tenant_id", "property_id", "room_id" });

            migrationBuilder.EnableTenantRowLevelSecurity("business_dates", "housekeeping");
            migrationBuilder.EnableTenantRowLevelSecurity("expected_arrivals", "housekeeping");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "business_dates",
                schema: "housekeeping");

            migrationBuilder.DropTable(
                name: "expected_arrivals",
                schema: "housekeeping");
        }
    }
}
