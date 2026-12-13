using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Housekeeping.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class InitialHousekeeping : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "housekeeping");

            migrationBuilder.CreateTable(
                name: "cleaning_tasks",
                schema: "housekeeping",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    assignee_id = table.Column<Guid>(type: "uuid", nullable: true),
                    priority_score = table.Column<int>(type: "integer", nullable: false),
                    due_by = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    source_request_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    stay_id = table.Column<Guid>(type: "uuid", nullable: true),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cleaning_tasks", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "in_house_stays",
                schema: "housekeeping",
                columns: table => new
                {
                    stay_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    expected_departure = table.Column<DateOnly>(type: "date", nullable: false),
                    vip = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_in_house_stays", x => new { x.tenant_id, x.stay_id });
                });

            migrationBuilder.CreateTable(
                name: "room_cleanliness",
                schema: "housekeeping",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    state = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_room_cleanliness", x => new { x.tenant_id, x.room_id });
                });

            migrationBuilder.CreateTable(
                name: "inspections",
                schema: "housekeeping",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cleaning_task_id = table.Column<Guid>(type: "uuid", nullable: false),
                    inspector_id = table.Column<Guid>(type: "uuid", nullable: false),
                    result = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    inspected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inspections", x => x.id);
                    table.ForeignKey(
                        name: "fk_inspections_cleaning_tasks_cleaning_task_id",
                        column: x => x.cleaning_task_id,
                        principalSchema: "housekeeping",
                        principalTable: "cleaning_tasks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_cleaning_tasks_tenant_id_assignee_id",
                schema: "housekeeping",
                table: "cleaning_tasks",
                columns: new[] { "tenant_id", "assignee_id" });

            migrationBuilder.CreateIndex(
                name: "ix_cleaning_tasks_tenant_id_property_id_status",
                schema: "housekeeping",
                table: "cleaning_tasks",
                columns: new[] { "tenant_id", "property_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_cleaning_tasks_departure",
                schema: "housekeeping",
                table: "cleaning_tasks",
                columns: new[] { "tenant_id", "stay_id", "room_id" },
                unique: true,
                filter: "type = 'Departure'");

            migrationBuilder.CreateIndex(
                name: "ux_cleaning_tasks_stayover",
                schema: "housekeeping",
                table: "cleaning_tasks",
                columns: new[] { "tenant_id", "stay_id", "business_date" },
                unique: true,
                filter: "type = 'Stayover'");

            migrationBuilder.CreateIndex(
                name: "ix_in_house_stays_tenant_id_property_id",
                schema: "housekeeping",
                table: "in_house_stays",
                columns: new[] { "tenant_id", "property_id" });

            migrationBuilder.CreateIndex(
                name: "ix_inspections_cleaning_task_id",
                schema: "housekeeping",
                table: "inspections",
                column: "cleaning_task_id");

            migrationBuilder.CreateIndex(
                name: "ix_inspections_tenant_id_cleaning_task_id",
                schema: "housekeeping",
                table: "inspections",
                columns: new[] { "tenant_id", "cleaning_task_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_room_cleanliness_tenant_id_property_id",
                schema: "housekeeping",
                table: "room_cleanliness",
                columns: new[] { "tenant_id", "property_id" });

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("room_cleanliness", "housekeeping");
            migrationBuilder.EnableTenantRowLevelSecurity("cleaning_tasks", "housekeeping");
            migrationBuilder.EnableTenantRowLevelSecurity("inspections", "housekeeping");
            migrationBuilder.EnableTenantRowLevelSecurity("in_house_stays", "housekeeping");

            // Integration events of the module (housekeeping.*), rule E1.
            migrationBuilder.CreateOutbox("housekeeping");

            // Consumers of FrontDesk's and PropertySetup's events, rule E2.
            migrationBuilder.CreateInbox("housekeeping");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropInbox("housekeeping");
            migrationBuilder.DropOutbox("housekeeping");
            migrationBuilder.DisableTenantRowLevelSecurity("room_cleanliness", "housekeeping");
            migrationBuilder.DisableTenantRowLevelSecurity("cleaning_tasks", "housekeeping");
            migrationBuilder.DisableTenantRowLevelSecurity("inspections", "housekeeping");
            migrationBuilder.DisableTenantRowLevelSecurity("in_house_stays", "housekeeping");

            migrationBuilder.DropTable(
                name: "in_house_stays",
                schema: "housekeeping");

            migrationBuilder.DropTable(
                name: "inspections",
                schema: "housekeeping");

            migrationBuilder.DropTable(
                name: "room_cleanliness",
                schema: "housekeeping");

            migrationBuilder.DropTable(
                name: "cleaning_tasks",
                schema: "housekeeping");
        }
    }
}
