using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.FrontDesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class NightAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "daily_figures",
                schema: "frontdesk",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    rooms_occupied = table.Column<int>(type: "integer", nullable: false),
                    arrivals = table.Column<int>(type: "integer", nullable: false),
                    departures = table.Column<int>(type: "integer", nullable: false),
                    no_shows = table.Column<int>(type: "integer", nullable: false),
                    room_charges = table.Column<int>(type: "integer", nullable: false),
                    room_revenue = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    currency = table.Column<string>(type: "char(3)", nullable: false),
                    captured_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_figures", x => new { x.tenant_id, x.property_id, x.business_date });
                });

            migrationBuilder.CreateTable(
                name: "night_audit_runs",
                schema: "frontdesk",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    started_by = table.Column<Guid>(type: "uuid", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_night_audit_runs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "room_charges_emitted",
                schema: "frontdesk",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stay_id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    currency = table.Column<string>(type: "char(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_room_charges_emitted", x => new { x.tenant_id, x.stay_id, x.business_date });
                });

            migrationBuilder.CreateTable(
                name: "night_audit_steps",
                schema: "frontdesk",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    result = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_night_audit_steps", x => new { x.tenant_id, x.run_id, x.number });
                    table.ForeignKey(
                        name: "fk_night_audit_steps_night_audit_runs_run_id",
                        column: x => x.run_id,
                        principalSchema: "frontdesk",
                        principalTable: "night_audit_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_night_audit_runs_tenant_id_property_id_business_date",
                schema: "frontdesk",
                table: "night_audit_runs",
                columns: new[] { "tenant_id", "property_id", "business_date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_night_audit_steps_run_id",
                schema: "frontdesk",
                table: "night_audit_steps",
                column: "run_id");

            migrationBuilder.CreateIndex(
                name: "ix_room_charges_emitted_tenant_id_property_id_business_date",
                schema: "frontdesk",
                table: "room_charges_emitted",
                columns: new[] { "tenant_id", "property_id", "business_date" });

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("night_audit_runs", "frontdesk");
            migrationBuilder.EnableTenantRowLevelSecurity("night_audit_steps", "frontdesk");
            migrationBuilder.EnableTenantRowLevelSecurity("room_charges_emitted", "frontdesk");
            migrationBuilder.EnableTenantRowLevelSecurity("daily_figures", "frontdesk");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DisableTenantRowLevelSecurity("night_audit_runs", "frontdesk");
            migrationBuilder.DisableTenantRowLevelSecurity("night_audit_steps", "frontdesk");
            migrationBuilder.DisableTenantRowLevelSecurity("room_charges_emitted", "frontdesk");
            migrationBuilder.DisableTenantRowLevelSecurity("daily_figures", "frontdesk");

            migrationBuilder.DropTable(
                name: "daily_figures",
                schema: "frontdesk");

            migrationBuilder.DropTable(
                name: "night_audit_steps",
                schema: "frontdesk");

            migrationBuilder.DropTable(
                name: "room_charges_emitted",
                schema: "frontdesk");

            migrationBuilder.DropTable(
                name: "night_audit_runs",
                schema: "frontdesk");
        }
    }
}
