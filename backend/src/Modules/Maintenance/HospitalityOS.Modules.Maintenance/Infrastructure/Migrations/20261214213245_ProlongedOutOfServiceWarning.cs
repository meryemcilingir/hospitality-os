using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.Maintenance.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class ProlongedOutOfServiceWarning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "prolonged_warned_at",
                schema: "maintenance",
                table: "operational_periods",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "prolonged_warned_at",
                schema: "maintenance",
                table: "operational_periods");
        }
    }
}
