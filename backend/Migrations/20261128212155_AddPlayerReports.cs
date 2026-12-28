using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leaderboard.Migrations;

/// <inheritdoc />
public partial class _20261128212155_AddPlayerReports : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PlayerReports",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                ReporterUserId = table.Column<int>(type: "int", nullable: false),
                TargetUserId = table.Column<int>(type: "int", nullable: false),
                GameId = table.Column<int>(type: "int", nullable: true),
                Reason = table.Column<int>(type: "int", nullable: false),
                Note = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                Status = table.Column<int>(type: "int", nullable: false),
                OpenTargetKey = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                Resolution = table.Column<int>(type: "int", nullable: true),
                InternalNote = table.Column<string>(type: "longtext", nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                ReviewedByUserId = table.Column<int>(type: "int", nullable: true),
                SubmittedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                ReviewedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                ClosedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayerReports", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlayerReports_Games_GameId",
                    column: x => x.GameId,
                    principalTable: "Games",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PlayerReports_Users_ReporterUserId",
                    column: x => x.ReporterUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PlayerReports_Users_ReviewedByUserId",
                    column: x => x.ReviewedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PlayerReports_Users_TargetUserId",
                    column: x => x.TargetUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            })
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateIndex(
            name: "IX_PlayerReports_GameId",
            table: "PlayerReports",
            column: "GameId");

        migrationBuilder.CreateIndex(
            name: "IX_PlayerReports_OpenTargetKey",
            table: "PlayerReports",
            column: "OpenTargetKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlayerReports_ReporterUserId",
            table: "PlayerReports",
            column: "ReporterUserId");

        migrationBuilder.CreateIndex(
            name: "IX_PlayerReports_ReviewedByUserId",
            table: "PlayerReports",
            column: "ReviewedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_PlayerReports_Status",
            table: "PlayerReports",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_PlayerReports_TargetUserId",
            table: "PlayerReports",
            column: "TargetUserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PlayerReports");
    }
}
