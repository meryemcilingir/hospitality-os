using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalityOS.Modules.PropertySetup.Infrastructure.Migrations
{
    /// <inheritdoc />
    internal partial class OosWarningDays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "oos_warning_days",
                schema: "property",
                table: "property_settings",
                type: "integer",
                nullable: false,
                defaultValue: 7);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "oos_warning_days",
                schema: "property",
                table: "property_settings");
        }
    }
}
