using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Reservations.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class RoomTypeInventory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "room_type_inventory",
                schema: "reservations",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    physical_count = table.Column<int>(type: "integer", nullable: false),
                    out_of_order = table.Column<int>(type: "integer", nullable: false),
                    sold = table.Column<int>(type: "integer", nullable: false),
                    blocked = table.Column<int>(type: "integer", nullable: false),
                    overbooking_limit = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_room_type_inventory", x => new { x.tenant_id, x.room_type_id, x.date });
                    table.CheckConstraint("ck_room_type_inventory_counts_not_negative", "physical_count >= 0 AND out_of_order >= 0 AND sold >= 0 AND blocked >= 0 AND overbooking_limit >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_room_type_inventory_tenant_id_property_id_date",
                schema: "reservations",
                table: "room_type_inventory",
                columns: new[] { "tenant_id", "property_id", "date" });

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("room_type_inventory", "reservations");

            // Integration events of the module (reservations.*), rule E1.
            migrationBuilder.CreateOutbox("reservations");

            // Consumers of PropertySetup's events (room types, rooms, settings), rule E2.
            migrationBuilder.CreateInbox("reservations");

            // The daily inventory job (task 1.3) lists (tenant, property) pairs as hos_platform (BYPASSRLS). Column-level
            // grant: the platform role can read these two columns and nothing else of the inventory (no counts, no
            // writes); the job's command then runs as hos_app under RLS in each tenant. Tested in the isolation suite.
            migrationBuilder.Sql("GRANT USAGE ON SCHEMA reservations TO hos_platform;");
            migrationBuilder.Sql("GRANT SELECT (tenant_id, property_id) ON reservations.room_type_inventory TO hos_platform;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("REVOKE SELECT (tenant_id, property_id) ON reservations.room_type_inventory FROM hos_platform;");
            migrationBuilder.DropInbox("reservations");
            migrationBuilder.DropOutbox("reservations");
            migrationBuilder.DisableTenantRowLevelSecurity("room_type_inventory", "reservations");

            migrationBuilder.DropTable(
                name: "room_type_inventory",
                schema: "reservations");
        }
    }
}
