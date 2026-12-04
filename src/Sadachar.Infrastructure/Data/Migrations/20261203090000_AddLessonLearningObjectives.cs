using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Sadachar.Infrastructure.Data;

#nullable disable

namespace Sadachar.Infrastructure.Data.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261203090000_AddLessonLearningObjectives")]
    public partial class AddLessonLearningObjectives : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.AddColumn<string>(
            name: "LearningObjectives", table: "Lessons", type: "nvarchar(4000)", maxLength: 4000,
            nullable: false, defaultValue: "");

        protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropColumn(
            name: "LearningObjectives", table: "Lessons");
    }
}
