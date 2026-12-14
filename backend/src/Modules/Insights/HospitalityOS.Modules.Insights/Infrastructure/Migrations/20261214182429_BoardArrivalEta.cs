using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Insights.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class BoardArrivalEta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeOnly>(
                name: "expected_arrival_time",
                schema: "insights",
                table: "board_arrivals",
                type: "time without time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "expected_arrival_time",
                schema: "insights",
                table: "board_arrivals");
        }
    }
}
