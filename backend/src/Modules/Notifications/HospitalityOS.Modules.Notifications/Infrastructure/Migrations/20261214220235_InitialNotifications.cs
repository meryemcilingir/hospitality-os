using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Notifications.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class InitialNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "notifications");

            migrationBuilder.CreateTable(
                name: "notifications",
                schema: "notifications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    severity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    parameters = table.Column<string>(type: "jsonb", nullable: false),
                    link = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    source_event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notifications", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_tenant_id_property_id_recipient_id_created_at",
                schema: "notifications",
                table: "notifications",
                columns: new[] { "tenant_id", "property_id", "recipient_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_tenant_id_source_event_id_recipient_id",
                schema: "notifications",
                table: "notifications",
                columns: new[] { "tenant_id", "source_event_id", "recipient_id" },
                unique: true);

            migrationBuilder.EnableTenantRowLevelSecurity("notifications", "notifications");
            migrationBuilder.CreateInbox("notifications");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropInbox("notifications");
            migrationBuilder.DropTable(
                name: "notifications",
                schema: "notifications");
        }
    }
}
