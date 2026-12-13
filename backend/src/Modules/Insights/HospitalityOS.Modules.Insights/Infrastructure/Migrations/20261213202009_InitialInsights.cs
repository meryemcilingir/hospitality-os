using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Insights.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class InitialInsights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "insights");

            migrationBuilder.CreateTable(
                name: "board_arrivals",
                schema: "insights",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_date = table.Column<DateOnly>(type: "date", nullable: false),
                    to_date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_board_arrivals", x => new { x.tenant_id, x.line_id });
                });

            migrationBuilder.CreateTable(
                name: "board_periods",
                schema: "insights",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    period_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    state = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    from_date = table.Column<DateOnly>(type: "date", nullable: false),
                    to_date = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_board_periods", x => new { x.tenant_id, x.period_id });
                });

            migrationBuilder.CreateTable(
                name: "board_room_types",
                schema: "insights",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_board_room_types", x => new { x.tenant_id, x.room_type_id });
                });

            migrationBuilder.CreateTable(
                name: "board_rooms",
                schema: "insights",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    floor = table.Column<int>(type: "integer", nullable: true),
                    room_type_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    occupancy = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    stay_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cleanliness = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    sequence = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_board_rooms", x => new { x.tenant_id, x.room_id });
                });

            migrationBuilder.CreateTable(
                name: "board_sequences",
                schema: "insights",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_board_sequences", x => new { x.tenant_id, x.property_id });
                });

            migrationBuilder.CreateTable(
                name: "board_stays",
                schema: "insights",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stay_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vip = table.Column<bool>(type: "boolean", nullable: false),
                    expected_departure = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_board_stays", x => new { x.tenant_id, x.stay_id });
                });

            migrationBuilder.CreateTable(
                name: "business_dates",
                schema: "insights",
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

            migrationBuilder.CreateIndex(
                name: "ix_board_arrivals_tenant_id_property_id_room_id",
                schema: "insights",
                table: "board_arrivals",
                columns: new[] { "tenant_id", "property_id", "room_id" });

            migrationBuilder.CreateIndex(
                name: "ix_board_periods_tenant_id_property_id_room_id",
                schema: "insights",
                table: "board_periods",
                columns: new[] { "tenant_id", "property_id", "room_id" });

            migrationBuilder.CreateIndex(
                name: "ix_board_rooms_tenant_id_property_id",
                schema: "insights",
                table: "board_rooms",
                columns: new[] { "tenant_id", "property_id" });

            migrationBuilder.CreateIndex(
                name: "ix_board_stays_tenant_id_line_id",
                schema: "insights",
                table: "board_stays",
                columns: new[] { "tenant_id", "line_id" });

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("board_arrivals", "insights");
            migrationBuilder.EnableTenantRowLevelSecurity("board_periods", "insights");
            migrationBuilder.EnableTenantRowLevelSecurity("board_room_types", "insights");
            migrationBuilder.EnableTenantRowLevelSecurity("board_rooms", "insights");
            migrationBuilder.EnableTenantRowLevelSecurity("board_sequences", "insights");
            migrationBuilder.EnableTenantRowLevelSecurity("board_stays", "insights");
            migrationBuilder.EnableTenantRowLevelSecurity("business_dates", "insights");

            // Consumers of the modules' events (read models), rule E2. Insights publishes nothing: no outbox.
            migrationBuilder.CreateInbox("insights");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropInbox("insights");
            migrationBuilder.DisableTenantRowLevelSecurity("board_arrivals", "insights");
            migrationBuilder.DisableTenantRowLevelSecurity("board_periods", "insights");
            migrationBuilder.DisableTenantRowLevelSecurity("board_room_types", "insights");
            migrationBuilder.DisableTenantRowLevelSecurity("board_rooms", "insights");
            migrationBuilder.DisableTenantRowLevelSecurity("board_sequences", "insights");
            migrationBuilder.DisableTenantRowLevelSecurity("board_stays", "insights");
            migrationBuilder.DisableTenantRowLevelSecurity("business_dates", "insights");

            migrationBuilder.DropTable(
                name: "board_arrivals",
                schema: "insights");

            migrationBuilder.DropTable(
                name: "board_periods",
                schema: "insights");

            migrationBuilder.DropTable(
                name: "board_room_types",
                schema: "insights");

            migrationBuilder.DropTable(
                name: "board_rooms",
                schema: "insights");

            migrationBuilder.DropTable(
                name: "board_sequences",
                schema: "insights");

            migrationBuilder.DropTable(
                name: "board_stays",
                schema: "insights");

            migrationBuilder.DropTable(
                name: "business_dates",
                schema: "insights");
        }
    }
}
