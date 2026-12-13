using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Maintenance.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class InitialMaintenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "maintenance");

            migrationBuilder.CreateTable(
                name: "business_dates",
                schema: "maintenance",
                columns: table => new
                {
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_business_dates", x => x.property_id);
                });

            migrationBuilder.CreateTable(
                name: "operational_periods",
                schema: "maintenance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    state = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    from_date = table.Column<DateOnly>(type: "date", nullable: false),
                    to_date = table.Column<DateOnly>(type: "date", nullable: true),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    work_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    returned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    returned_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_operational_periods", x => x.id);
                    table.CheckConstraint("ck_operational_periods_ooo_end", "state <> 'OutOfOrder' OR to_date IS NOT NULL");
                    table.CheckConstraint("ck_operational_periods_range", "to_date IS NULL OR to_date >= from_date");
                    table.CheckConstraint("ck_operational_periods_state", "state IN ('OutOfOrder', 'OutOfService')");
                });

            migrationBuilder.CreateTable(
                name: "work_orders",
                schema: "maintenance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: true),
                    location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    priority = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    assignee_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reported_by = table.Column<Guid>(type: "uuid", nullable: true),
                    source_request_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_orders", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_business_dates_tenant_id_property_id",
                schema: "maintenance",
                table: "business_dates",
                columns: new[] { "tenant_id", "property_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_operational_periods_tenant_id_property_id_room_id",
                schema: "maintenance",
                table: "operational_periods",
                columns: new[] { "tenant_id", "property_id", "room_id" });

            migrationBuilder.CreateIndex(
                name: "ix_work_orders_tenant_id_assignee_id",
                schema: "maintenance",
                table: "work_orders",
                columns: new[] { "tenant_id", "assignee_id" });

            migrationBuilder.CreateIndex(
                name: "ix_work_orders_tenant_id_property_id_status",
                schema: "maintenance",
                table: "work_orders",
                columns: new[] { "tenant_id", "property_id", "status" });

            // Periods of one room never overlap (open-ended OOS = unbounded range); final guard under races.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS btree_gist WITH SCHEMA maintenance;");
            migrationBuilder.Sql(
                "ALTER TABLE maintenance.operational_periods ADD CONSTRAINT ex_operational_periods_no_overlap " +
                "EXCLUDE USING gist (tenant_id WITH =, room_id WITH =, daterange(from_date, to_date, '[)') WITH &&);");

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("work_orders", "maintenance");
            migrationBuilder.EnableTenantRowLevelSecurity("operational_periods", "maintenance");
            migrationBuilder.EnableTenantRowLevelSecurity("business_dates", "maintenance");

            // Integration events of the module (maintenance.*), rule E1.
            migrationBuilder.CreateOutbox("maintenance");

            // Consumer of FrontDesk's business date, rule E2.
            migrationBuilder.CreateInbox("maintenance");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropInbox("maintenance");
            migrationBuilder.DropOutbox("maintenance");
            migrationBuilder.DisableTenantRowLevelSecurity("work_orders", "maintenance");
            migrationBuilder.DisableTenantRowLevelSecurity("operational_periods", "maintenance");
            migrationBuilder.DisableTenantRowLevelSecurity("business_dates", "maintenance");
            migrationBuilder.Sql("ALTER TABLE maintenance.operational_periods DROP CONSTRAINT IF EXISTS ex_operational_periods_no_overlap;");

            migrationBuilder.DropTable(
                name: "business_dates",
                schema: "maintenance");

            migrationBuilder.DropTable(
                name: "operational_periods",
                schema: "maintenance");

            migrationBuilder.DropTable(
                name: "work_orders",
                schema: "maintenance");
        }
    }
}
