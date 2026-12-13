using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Insights.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class PropertyTimeZones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "properties",
                schema: "insights",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    time_zone_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_properties", x => new { x.tenant_id, x.property_id });
                });

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("properties", "insights");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DisableTenantRowLevelSecurity("properties", "insights");

            migrationBuilder.DropTable(
                name: "properties",
                schema: "insights");
        }
    }
}
