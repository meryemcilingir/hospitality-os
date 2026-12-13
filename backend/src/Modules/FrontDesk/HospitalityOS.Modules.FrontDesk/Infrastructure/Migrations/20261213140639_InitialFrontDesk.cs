using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.FrontDesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class InitialFrontDesk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "frontdesk");

            migrationBuilder.CreateTable(
                name: "business_days",
                schema: "frontdesk",
                columns: table => new
                {
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_business_days", x => x.property_id);
                });

            migrationBuilder.CreateTable(
                name: "check_in_overrides",
                schema: "frontdesk",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stay_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cleanliness = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    overridden_by = table.Column<Guid>(type: "uuid", nullable: true),
                    overridden_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_check_in_overrides", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "room_occupancy",
                schema: "frontdesk",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    state = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    stay_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_room_occupancy", x => new { x.tenant_id, x.room_id });
                });

            migrationBuilder.CreateTable(
                name: "stays",
                schema: "frontdesk",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    current_room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    arrival = table.Column<DateOnly>(type: "date", nullable: false),
                    expected_departure = table.Column<DateOnly>(type: "date", nullable: false),
                    checked_in_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    checked_in_by = table.Column<Guid>(type: "uuid", nullable: true),
                    checked_out_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    departed_on = table.Column<DateOnly>(type: "date", nullable: true),
                    is_walk_in = table.Column<bool>(type: "boolean", nullable: false),
                    vip = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stays", x => x.id);
                    table.CheckConstraint("ck_stays_departure_after_arrival", "expected_departure > arrival");
                });

            migrationBuilder.CreateIndex(
                name: "ix_business_days_tenant_id_property_id",
                schema: "frontdesk",
                table: "business_days",
                columns: new[] { "tenant_id", "property_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_check_in_overrides_tenant_id_stay_id",
                schema: "frontdesk",
                table: "check_in_overrides",
                columns: new[] { "tenant_id", "stay_id" });

            migrationBuilder.CreateIndex(
                name: "ix_room_occupancy_tenant_id_stay_id",
                schema: "frontdesk",
                table: "room_occupancy",
                columns: new[] { "tenant_id", "stay_id" },
                unique: true,
                filter: "stay_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_stays_tenant_id_line_id",
                schema: "frontdesk",
                table: "stays",
                columns: new[] { "tenant_id", "line_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stays_tenant_id_property_id_status",
                schema: "frontdesk",
                table: "stays",
                columns: new[] { "tenant_id", "property_id", "status" });

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("business_days", "frontdesk");
            migrationBuilder.EnableTenantRowLevelSecurity("stays", "frontdesk");
            migrationBuilder.EnableTenantRowLevelSecurity("room_occupancy", "frontdesk");
            migrationBuilder.EnableTenantRowLevelSecurity("check_in_overrides", "frontdesk");

            // Integration events of the module (frontdesk.*), rule E1.
            migrationBuilder.CreateOutbox("frontdesk");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropOutbox("frontdesk");
            migrationBuilder.DisableTenantRowLevelSecurity("business_days", "frontdesk");
            migrationBuilder.DisableTenantRowLevelSecurity("stays", "frontdesk");
            migrationBuilder.DisableTenantRowLevelSecurity("room_occupancy", "frontdesk");
            migrationBuilder.DisableTenantRowLevelSecurity("check_in_overrides", "frontdesk");

            migrationBuilder.DropTable(
                name: "business_days",
                schema: "frontdesk");

            migrationBuilder.DropTable(
                name: "check_in_overrides",
                schema: "frontdesk");

            migrationBuilder.DropTable(
                name: "room_occupancy",
                schema: "frontdesk");

            migrationBuilder.DropTable(
                name: "stays",
                schema: "frontdesk");
        }
    }
}
