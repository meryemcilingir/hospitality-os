using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Reservations.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class LineDeparture : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "departed_on",
                schema: "reservations",
                table: "reservation_lines",
                type: "date",
                nullable: true);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.DropColumn(
                name: "departed_on",
                schema: "reservations",
                table: "reservation_lines");
        }
    }
}
