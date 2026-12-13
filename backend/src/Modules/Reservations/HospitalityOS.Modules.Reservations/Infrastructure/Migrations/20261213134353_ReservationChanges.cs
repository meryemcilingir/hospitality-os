using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Reservations.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class ReservationChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "cancellation_penalty",
                schema: "reservations",
                table: "reservations",
                type: "numeric(19,4)",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "cancelled_at",
                schema: "reservations",
                table: "reservations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                schema: "reservations",
                table: "reservations",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            // ADD COLUMN … DEFAULT fills existing rows without reading them (an UPDATE would see no row: forced RLS
            // applies to the migrator too); the default is not part of the model.
            migrationBuilder.Sql("ALTER TABLE reservations.reservations ALTER COLUMN updated_at DROP DEFAULT;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.DropColumn(
                name: "cancellation_penalty",
                schema: "reservations",
                table: "reservations");

            migrationBuilder.DropColumn(
                name: "cancelled_at",
                schema: "reservations",
                table: "reservations");

            migrationBuilder.DropColumn(
                name: "updated_at",
                schema: "reservations",
                table: "reservations");
        }
    }
}
