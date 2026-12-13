using System;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Reservations.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class InitialReservationsRates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "reservations");

            migrationBuilder.CreateTable(
                name: "cancellation_policies",
                schema: "reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    free_until_hours_before_arrival = table.Column<int>(type: "integer", nullable: false),
                    penalty_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    penalty_value = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cancellation_policies", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "rate_plans",
                schema: "reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    meal_plan = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    cancellation_policy_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_derived = table.Column<bool>(type: "boolean", nullable: false),
                    parent_rate_plan_id = table.Column<Guid>(type: "uuid", nullable: true),
                    derivation = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    derivation_value = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rate_plans", x => x.id);
                    table.CheckConstraint("ck_rate_plans_derivation", "(is_derived AND parent_rate_plan_id IS NOT NULL AND derivation IS NOT NULL AND derivation_value > 0 AND derivation_value < 100) OR (NOT is_derived AND parent_rate_plan_id IS NULL AND derivation IS NULL AND derivation_value IS NULL)");
                    table.ForeignKey(
                        name: "fk_rate_plans_cancellation_policies_cancellation_policy_id",
                        column: x => x.cancellation_policy_id,
                        principalSchema: "reservations",
                        principalTable: "cancellation_policies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_rate_plans_rate_plans_parent_rate_plan_id",
                        column: x => x.parent_rate_plan_id,
                        principalSchema: "reservations",
                        principalTable: "rate_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "daily_rates",
                schema: "reservations",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rate_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    property_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    currency = table.Column<string>(type: "char(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_rates", x => new { x.tenant_id, x.rate_plan_id, x.room_type_id, x.date });
                    table.CheckConstraint("ck_daily_rates_amount_positive", "amount > 0");
                    table.ForeignKey(
                        name: "fk_daily_rates_rate_plans_rate_plan_id",
                        column: x => x.rate_plan_id,
                        principalSchema: "reservations",
                        principalTable: "rate_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_cancellation_policies_tenant_id_property_id_code",
                schema: "reservations",
                table: "cancellation_policies",
                columns: new[] { "tenant_id", "property_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_daily_rates_rate_plan_id",
                schema: "reservations",
                table: "daily_rates",
                column: "rate_plan_id");

            migrationBuilder.CreateIndex(
                name: "ix_daily_rates_tenant_id_property_id_date",
                schema: "reservations",
                table: "daily_rates",
                columns: new[] { "tenant_id", "property_id", "date" });

            migrationBuilder.CreateIndex(
                name: "ix_rate_plans_cancellation_policy_id",
                schema: "reservations",
                table: "rate_plans",
                column: "cancellation_policy_id");

            migrationBuilder.CreateIndex(
                name: "ix_rate_plans_parent_rate_plan_id",
                schema: "reservations",
                table: "rate_plans",
                column: "parent_rate_plan_id");

            migrationBuilder.CreateIndex(
                name: "ix_rate_plans_tenant_id_property_id_code",
                schema: "reservations",
                table: "rate_plans",
                columns: new[] { "tenant_id", "property_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_rate_plans_one_base_plan_per_property",
                schema: "reservations",
                table: "rate_plans",
                columns: new[] { "tenant_id", "property_id" },
                unique: true,
                filter: "NOT is_derived");

            // Rule T2 / ADR-0012: forced RLS on every tenant-scoped table.
            migrationBuilder.EnableTenantRowLevelSecurity("cancellation_policies", "reservations");
            migrationBuilder.EnableTenantRowLevelSecurity("rate_plans", "reservations");
            migrationBuilder.EnableTenantRowLevelSecurity("daily_rates", "reservations");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DisableTenantRowLevelSecurity("cancellation_policies", "reservations");
            migrationBuilder.DisableTenantRowLevelSecurity("rate_plans", "reservations");
            migrationBuilder.DisableTenantRowLevelSecurity("daily_rates", "reservations");

            migrationBuilder.DropTable(
                name: "daily_rates",
                schema: "reservations");

            migrationBuilder.DropTable(
                name: "rate_plans",
                schema: "reservations");

            migrationBuilder.DropTable(
                name: "cancellation_policies",
                schema: "reservations");
        }
    }
}
