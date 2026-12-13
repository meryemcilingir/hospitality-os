using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Reservations.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class Reservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reservations",
                schema: "reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    confirmation_number = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    arrival = table.Column<DateOnly>(type: "date", nullable: false),
                    departure = table.Column<DateOnly>(type: "date", nullable: false),
                    source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    booker_guest_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    currency = table.Column<string>(type: "char(3)", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    booker_email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    booker_first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    booker_language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    booker_last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    booker_phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    booker_vip_level = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reservations", x => x.id);
                    table.CheckConstraint("ck_reservations_departure_after_arrival", "departure > arrival");
                });

            migrationBuilder.CreateTable(
                name: "reservation_lines",
                schema: "reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rate_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rate_plan_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    rate_plan_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    meal_plan = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    adults = table.Column<int>(type: "integer", nullable: false),
                    children = table.Column<int>(type: "integer", nullable: false),
                    policy_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    policy_free_until_hours_before_arrival = table.Column<int>(type: "integer", nullable: false),
                    policy_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    policy_penalty_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    policy_penalty_value = table.Column<decimal>(type: "numeric(19,4)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reservation_lines", x => x.id);
                    table.CheckConstraint("ck_reservation_lines_party", "adults >= 1 AND children >= 0");
                    table.ForeignKey(
                        name: "fk_reservation_lines_reservations_reservation_id",
                        column: x => x.reservation_id,
                        principalSchema: "reservations",
                        principalTable: "reservations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "reservation_nights",
                schema: "reservations",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    currency = table.Column<string>(type: "char(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reservation_nights", x => new { x.tenant_id, x.line_id, x.date });
                    table.ForeignKey(
                        name: "fk_reservation_nights_reservation_lines_line_id",
                        column: x => x.line_id,
                        principalSchema: "reservations",
                        principalTable: "reservation_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_reservation_lines_reservation_id",
                schema: "reservations",
                table: "reservation_lines",
                column: "reservation_id");

            migrationBuilder.CreateIndex(
                name: "ix_reservation_lines_tenant_id_reservation_id",
                schema: "reservations",
                table: "reservation_lines",
                columns: new[] { "tenant_id", "reservation_id" });

            migrationBuilder.CreateIndex(
                name: "ix_reservation_nights_line_id",
                schema: "reservations",
                table: "reservation_nights",
                column: "line_id");

            migrationBuilder.CreateIndex(
                name: "ix_reservations_tenant_id_confirmation_number",
                schema: "reservations",
                table: "reservations",
                columns: new[] { "tenant_id", "confirmation_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_reservations_tenant_id_property_id_arrival",
                schema: "reservations",
                table: "reservations",
                columns: new[] { "tenant_id", "property_id", "arrival" });

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("reservations", "reservations");
            migrationBuilder.EnableTenantRowLevelSecurity("reservation_lines", "reservations");
            migrationBuilder.EnableTenantRowLevelSecurity("reservation_nights", "reservations");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DisableTenantRowLevelSecurity("reservations", "reservations");
            migrationBuilder.DisableTenantRowLevelSecurity("reservation_lines", "reservations");
            migrationBuilder.DisableTenantRowLevelSecurity("reservation_nights", "reservations");

            migrationBuilder.DropTable(
                name: "reservation_nights",
                schema: "reservations");

            migrationBuilder.DropTable(
                name: "reservation_lines",
                schema: "reservations");

            migrationBuilder.DropTable(
                name: "reservations",
                schema: "reservations");
        }
    }
}
