using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Insights.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class OpsTimeline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "timeline_entries",
                schema: "insights",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<long>(type: "bigint", nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    module = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    summary_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    summary_args = table.Column<string>(type: "jsonb", nullable: false),
                    actor_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    room_id = table.Column<Guid>(type: "uuid", nullable: true),
                    room_number = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    correlation_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    payload = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_timeline_entries", x => new { x.tenant_id, x.property_id, x.sequence });
                });

            migrationBuilder.CreateTable(
                name: "timeline_sequences",
                schema: "insights",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_timeline_sequences", x => new { x.tenant_id, x.property_id });
                });

            migrationBuilder.CreateIndex(
                name: "ix_timeline_entries_tenant_id_event_id",
                schema: "insights",
                table: "timeline_entries",
                columns: new[] { "tenant_id", "event_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_timeline_entries_tenant_id_property_id_occurred_at",
                schema: "insights",
                table: "timeline_entries",
                columns: new[] { "tenant_id", "property_id", "occurred_at" });

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("timeline_entries", "insights");
            migrationBuilder.EnableTenantRowLevelSecurity("timeline_sequences", "insights");

            // The daily retention job lists (tenant, property) pairs as hos_platform: these two columns only (ADR-0014 note).
            // Insights has no outbox, so the schema grants hos_platform nothing else (USAGE only to reach this table).
            migrationBuilder.Sql("GRANT USAGE ON SCHEMA insights TO hos_platform;");
            migrationBuilder.Sql("GRANT SELECT (tenant_id, property_id) ON insights.timeline_entries TO hos_platform;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("REVOKE SELECT (tenant_id, property_id) ON insights.timeline_entries FROM hos_platform;");
            migrationBuilder.Sql("REVOKE USAGE ON SCHEMA insights FROM hos_platform;");
            migrationBuilder.DisableTenantRowLevelSecurity("timeline_entries", "insights");
            migrationBuilder.DisableTenantRowLevelSecurity("timeline_sequences", "insights");

            migrationBuilder.DropTable(
                name: "timeline_entries",
                schema: "insights");

            migrationBuilder.DropTable(
                name: "timeline_sequences",
                schema: "insights");
        }
    }
}
