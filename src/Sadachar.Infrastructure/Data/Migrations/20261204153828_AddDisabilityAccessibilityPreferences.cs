using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sadachar.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDisabilityAccessibilityPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "LargeTargets",
                table: "AccessibilityPreferences",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SimpleLanguage",
                table: "AccessibilityPreferences",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "VisualAlerts",
                table: "AccessibilityPreferences",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "VoiceControl",
                table: "AccessibilityPreferences",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LargeTargets",
                table: "AccessibilityPreferences");

            migrationBuilder.DropColumn(
                name: "SimpleLanguage",
                table: "AccessibilityPreferences");

            migrationBuilder.DropColumn(
                name: "VisualAlerts",
                table: "AccessibilityPreferences");

            migrationBuilder.DropColumn(
                name: "VoiceControl",
                table: "AccessibilityPreferences");
        }
    }
}
