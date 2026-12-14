using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Reservations.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class ExpectedArrivalTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeOnly>(
                name: "expected_arrival_time",
                schema: "reservations",
                table: "reservations",
                type: "time without time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "expected_arrival_time",
                schema: "reservations",
                table: "reservations");
        }
    }
}
