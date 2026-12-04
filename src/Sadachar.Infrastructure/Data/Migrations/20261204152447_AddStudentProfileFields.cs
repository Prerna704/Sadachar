using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sadachar.Infrastructure.Data.Migrations;

public partial class AddStudentProfileFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ProfilePhotoUrl",
            table: "AspNetUsers",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "StudentCategory",
            table: "AspNetUsers",
            type: "nvarchar(1)",
            maxLength: 1,
            nullable: false,
            defaultValue: "A");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ProfilePhotoUrl",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "StudentCategory",
            table: "AspNetUsers");
    }
}
