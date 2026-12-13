using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class InitialBilling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "billing");

            migrationBuilder.CreateTable(
                name: "folios",
                schema: "billing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stay_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    currency = table.Column<string>(type: "char(3)", nullable: false),
                    balance = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_folios", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "folio_entries",
                schema: "billing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    folio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    source_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    source_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    reverses_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reversed_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    payment_method = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    payment_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    posted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    posted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    currency = table.Column<string>(type: "char(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_folio_entries", x => x.id);
                    table.CheckConstraint("ck_folio_entries_amount_positive", "amount > 0");
                    table.CheckConstraint("ck_folio_entries_reversal", "(type = 'Reversal') = (reverses_entry_id IS NOT NULL AND reversed_type IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_folio_entries_folios_folio_id",
                        column: x => x.folio_id,
                        principalSchema: "billing",
                        principalTable: "folios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_folio_entries_folio_id",
                schema: "billing",
                table: "folio_entries",
                column: "folio_id");

            migrationBuilder.CreateIndex(
                name: "ix_folio_entries_tenant_id_folio_id",
                schema: "billing",
                table: "folio_entries",
                columns: new[] { "tenant_id", "folio_id" });

            migrationBuilder.CreateIndex(
                name: "ux_folio_entries_reversed_once",
                schema: "billing",
                table: "folio_entries",
                columns: new[] { "tenant_id", "reverses_entry_id" },
                unique: true,
                filter: "reverses_entry_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_folio_entries_source",
                schema: "billing",
                table: "folio_entries",
                columns: new[] { "tenant_id", "source_type", "source_id" },
                unique: true,
                filter: "source_type IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_folios_tenant_id_stay_id",
                schema: "billing",
                table: "folios",
                columns: new[] { "tenant_id", "stay_id" },
                unique: true);

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("folios", "billing");
            migrationBuilder.EnableTenantRowLevelSecurity("folio_entries", "billing");

            // Integration events of the module (billing.*), rule E1.
            migrationBuilder.CreateOutbox("billing");

            // Consumers of FrontDesk's events (folio opening, room charges), rule E2.
            migrationBuilder.CreateInbox("billing");

            // ADR-0010, B1: the folio ledger is insert-only for the application role — enforced by grants, not by code.
            migrationBuilder.Sql("REVOKE UPDATE, DELETE, TRUNCATE ON billing.folio_entries FROM hos_app;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropInbox("billing");
            migrationBuilder.DropOutbox("billing");
            migrationBuilder.DisableTenantRowLevelSecurity("folios", "billing");
            migrationBuilder.DisableTenantRowLevelSecurity("folio_entries", "billing");

            migrationBuilder.DropTable(
                name: "folio_entries",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "folios",
                schema: "billing");
        }
    }
}
