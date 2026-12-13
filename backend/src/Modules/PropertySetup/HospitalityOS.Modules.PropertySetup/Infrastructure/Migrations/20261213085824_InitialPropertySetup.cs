using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.PropertySetup.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class InitialPropertySetup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "property");

            migrationBuilder.CreateTable(
                name: "floors",
                schema: "property",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_floors", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "property_settings",
                schema: "property",
                columns: table => new
                {
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    time_zone_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    currency = table.Column<string>(type: "char(3)", nullable: false),
                    check_in_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    check_out_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    default_language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    languages = table.Column<string[]>(type: "text[]", nullable: false),
                    inspection_required = table.Column<bool>(type: "boolean", nullable: false),
                    room_charge_allowed = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reversal_limit_amount = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    reversal_limit_currency = table.Column<string>(type: "char(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_property_settings", x => x.property_id);
                });

            migrationBuilder.CreateTable(
                name: "room_types",
                schema: "property",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    base_occupancy = table.Column<int>(type: "integer", nullable: false),
                    max_occupancy = table.Column<int>(type: "integer", nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    amenities = table.Column<string[]>(type: "text[]", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_room_types", x => x.id);
                    table.CheckConstraint("ck_room_types_occupancy", "base_occupancy >= 1 AND base_occupancy <= max_occupancy AND max_occupancy <= 12");
                });

            migrationBuilder.CreateTable(
                name: "rooms",
                schema: "property",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    floor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    features = table.Column<string[]>(type: "text[]", nullable: false),
                    static_qr_code = table.Column<string>(type: "character varying(22)", maxLength: 22, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rooms", x => x.id);
                    table.ForeignKey(
                        name: "fk_rooms_floors_floor_id",
                        column: x => x.floor_id,
                        principalSchema: "property",
                        principalTable: "floors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_rooms_room_types_room_type_id",
                        column: x => x.room_type_id,
                        principalSchema: "property",
                        principalTable: "room_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_floors_tenant_id_property_id_number",
                schema: "property",
                table: "floors",
                columns: new[] { "tenant_id", "property_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_property_settings_tenant_id_property_id",
                schema: "property",
                table: "property_settings",
                columns: new[] { "tenant_id", "property_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_room_types_tenant_id_property_id_code",
                schema: "property",
                table: "room_types",
                columns: new[] { "tenant_id", "property_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_rooms_floor_id",
                schema: "property",
                table: "rooms",
                column: "floor_id");

            migrationBuilder.CreateIndex(
                name: "ix_rooms_room_type_id",
                schema: "property",
                table: "rooms",
                column: "room_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_rooms_static_qr_code",
                schema: "property",
                table: "rooms",
                column: "static_qr_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_rooms_tenant_id_floor_id",
                schema: "property",
                table: "rooms",
                columns: new[] { "tenant_id", "floor_id" });

            migrationBuilder.CreateIndex(
                name: "ix_rooms_tenant_id_property_id_number",
                schema: "property",
                table: "rooms",
                columns: new[] { "tenant_id", "property_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_rooms_tenant_id_room_type_id",
                schema: "property",
                table: "rooms",
                columns: new[] { "tenant_id", "room_type_id" });

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("property_settings", "property");
            migrationBuilder.EnableTenantRowLevelSecurity("floors", "property");
            migrationBuilder.EnableTenantRowLevelSecurity("room_types", "property");
            migrationBuilder.EnableTenantRowLevelSecurity("rooms", "property");

            // Integration events of the module (property.*), rule E1.
            migrationBuilder.CreateOutbox("property");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropOutbox("property");
            migrationBuilder.DisableTenantRowLevelSecurity("property_settings", "property");
            migrationBuilder.DisableTenantRowLevelSecurity("floors", "property");
            migrationBuilder.DisableTenantRowLevelSecurity("room_types", "property");
            migrationBuilder.DisableTenantRowLevelSecurity("rooms", "property");

            migrationBuilder.DropTable(
                name: "property_settings",
                schema: "property");

            migrationBuilder.DropTable(
                name: "rooms",
                schema: "property");

            migrationBuilder.DropTable(
                name: "floors",
                schema: "property");

            migrationBuilder.DropTable(
                name: "room_types",
                schema: "property");
        }
    }
}
