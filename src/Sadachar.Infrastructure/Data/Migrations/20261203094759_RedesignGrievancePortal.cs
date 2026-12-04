using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sadachar.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class RedesignGrievancePortal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GrievanceTickets_StudentId",
                table: "GrievanceTickets");

            migrationBuilder.AlterColumn<string>(
                name: "ResolutionNotes",
                table: "GrievanceTickets",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "IssueDescription",
                table: "GrievanceTickets",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "GrievanceTickets",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Subject",
                table: "GrievanceTickets",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                UPDATE GrievanceTickets
                SET Category = CASE
                        WHEN LEFT(IssueDescription, 10) = '[Category:' AND CHARINDEX(']', IssueDescription) > 11
                            THEN SUBSTRING(IssueDescription, 12, CHARINDEX(']', IssueDescription) - 12)
                        ELSE 'Other'
                    END,
                    Subject = CASE
                        WHEN CHARINDEX('] ', IssueDescription) > 0
                             AND LTRIM(RTRIM(SUBSTRING(IssueDescription, CHARINDEX('] ', IssueDescription) + 2, 4000))) <> ''
                            THEN LEFT(LTRIM(RTRIM(SUBSTRING(IssueDescription, CHARINDEX('] ', IssueDescription) + 2, 4000))), 200)
                        WHEN LTRIM(RTRIM(IssueDescription)) <> '' THEN LEFT(LTRIM(RTRIM(IssueDescription)), 200)
                        ELSE 'Existing support request'
                    END,
                    SLAExpiryDateTime = DATEADD(hour, 72, CreatedAt)
                """);

            migrationBuilder.CreateTable(
                name: "GrievanceAttachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    UploadedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GrievanceAttachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GrievanceAttachments_GrievanceTickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "GrievanceTickets",
                        principalColumn: "TicketId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GrievanceUpdates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Message = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    StudentViewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GrievanceUpdates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GrievanceUpdates_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_GrievanceUpdates_GrievanceTickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "GrievanceTickets",
                        principalColumn: "TicketId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GrievanceTickets_StudentId_CreatedAt",
                table: "GrievanceTickets",
                columns: new[] { "StudentId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_GrievanceAttachments_TicketId",
                table: "GrievanceAttachments",
                column: "TicketId");

            migrationBuilder.CreateIndex(
                name: "IX_GrievanceUpdates_ActorUserId",
                table: "GrievanceUpdates",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_GrievanceUpdates_TicketId_CreatedAtUtc",
                table: "GrievanceUpdates",
                columns: new[] { "TicketId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GrievanceAttachments");

            migrationBuilder.DropTable(
                name: "GrievanceUpdates");

            migrationBuilder.DropIndex(
                name: "IX_GrievanceTickets_StudentId_CreatedAt",
                table: "GrievanceTickets");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "GrievanceTickets");

            migrationBuilder.DropColumn(
                name: "Subject",
                table: "GrievanceTickets");

            migrationBuilder.AlterColumn<string>(
                name: "ResolutionNotes",
                table: "GrievanceTickets",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "IssueDescription",
                table: "GrievanceTickets",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(4000)",
                oldMaxLength: 4000);

            migrationBuilder.CreateIndex(
                name: "IX_GrievanceTickets_StudentId",
                table: "GrievanceTickets",
                column: "StudentId");
        }
    }
}
