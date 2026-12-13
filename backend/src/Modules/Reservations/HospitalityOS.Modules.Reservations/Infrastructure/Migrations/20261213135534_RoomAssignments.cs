using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Reservations.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class RoomAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "room_assignments",
                schema: "reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_type_change = table.Column<bool>(type: "boolean", nullable: false),
                    from_date = table.Column<DateOnly>(type: "date", nullable: false),
                    to_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    assigned_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_room_assignments", x => x.id);
                    table.CheckConstraint("ck_room_assignments_period", "to_date > from_date");
                });

            migrationBuilder.CreateIndex(
                name: "ix_room_assignments_tenant_id_line_id",
                schema: "reservations",
                table: "room_assignments",
                columns: new[] { "tenant_id", "line_id" });

            migrationBuilder.CreateIndex(
                name: "ix_room_assignments_tenant_id_property_id_room_id",
                schema: "reservations",
                table: "room_assignments",
                columns: new[] { "tenant_id", "property_id", "room_id" });

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("room_assignments", "reservations");

            // R6, final guard (data-and-persistence.md §4.2): two active segments never overlap for the same room — holds
            // under races and bugs. btree_gist (trusted extension; hos_migrator has CREATE on the database) lets the
            // GiST index compare uuids with "=". Installed in this schema: hos_migrator may not create in public.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS btree_gist WITH SCHEMA reservations;");
            migrationBuilder.Sql("""
                ALTER TABLE reservations.room_assignments
                  ADD CONSTRAINT ex_room_assignments_no_overlap
                  EXCLUDE USING gist (tenant_id WITH =, room_id WITH =, daterange(from_date, to_date, '[)') WITH &&)
                  WHERE (status = 'Active');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE reservations.room_assignments DROP CONSTRAINT IF EXISTS ex_room_assignments_no_overlap;");
            migrationBuilder.DisableTenantRowLevelSecurity("room_assignments", "reservations");

            migrationBuilder.DropTable(
                name: "room_assignments",
                schema: "reservations");
        }
    }
}
