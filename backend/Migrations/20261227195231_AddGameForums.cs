using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leaderboard.Migrations;

/// <inheritdoc />
public partial class _20261227195231_AddGameForums : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "GameForumPosts",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                GameId = table.Column<int>(type: "int", nullable: false),
                AuthorUserId = table.Column<int>(type: "int", nullable: false),
                Title = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                Content = table.Column<string>(type: "varchar(5000)", maxLength: 5000, nullable: false)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                ModeratedByUserId = table.Column<int>(type: "int", nullable: true),
                ModeratedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                ModerationReason = table.Column<string>(type: "longtext", nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GameForumPosts", x => x.Id);
                table.ForeignKey(
                    name: "FK_GameForumPosts_Games_GameId",
                    column: x => x.GameId,
                    principalTable: "Games",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_GameForumPosts_Users_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_GameForumPosts_Users_ModeratedByUserId",
                    column: x => x.ModeratedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            })
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateTable(
            name: "GameForumReplies",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                PostId = table.Column<int>(type: "int", nullable: false),
                AuthorUserId = table.Column<int>(type: "int", nullable: false),
                Content = table.Column<string>(type: "varchar(5000)", maxLength: 5000, nullable: false)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                ModeratedByUserId = table.Column<int>(type: "int", nullable: true),
                ModeratedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                ModerationReason = table.Column<string>(type: "longtext", nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GameForumReplies", x => x.Id);
                table.ForeignKey(
                    name: "FK_GameForumReplies_GameForumPosts_PostId",
                    column: x => x.PostId,
                    principalTable: "GameForumPosts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_GameForumReplies_Users_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_GameForumReplies_Users_ModeratedByUserId",
                    column: x => x.ModeratedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            })
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateTable(
            name: "GameForumReports",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                ReporterUserId = table.Column<int>(type: "int", nullable: false),
                GameId = table.Column<int>(type: "int", nullable: false),
                PostId = table.Column<int>(type: "int", nullable: false),
                Reason = table.Column<int>(type: "int", nullable: false),
                Note = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                Status = table.Column<int>(type: "int", nullable: false),
                ReviewedByUserId = table.Column<int>(type: "int", nullable: true),
                Resolution = table.Column<int>(type: "int", nullable: true),
                ResolutionNote = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                ReviewedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                ClosedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GameForumReports", x => x.Id);
                table.ForeignKey(
                    name: "FK_GameForumReports_GameForumPosts_PostId",
                    column: x => x.PostId,
                    principalTable: "GameForumPosts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_GameForumReports_Games_GameId",
                    column: x => x.GameId,
                    principalTable: "Games",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_GameForumReports_Users_ReporterUserId",
                    column: x => x.ReporterUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_GameForumReports_Users_ReviewedByUserId",
                    column: x => x.ReviewedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            })
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateIndex(
            name: "IX_GameForumPosts_AuthorUserId",
            table: "GameForumPosts",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_GameForumPosts_GameId_CreatedAt",
            table: "GameForumPosts",
            columns: new[] { "GameId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_GameForumPosts_ModeratedByUserId",
            table: "GameForumPosts",
            column: "ModeratedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_GameForumReplies_AuthorUserId",
            table: "GameForumReplies",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_GameForumReplies_ModeratedByUserId",
            table: "GameForumReplies",
            column: "ModeratedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_GameForumReplies_PostId_CreatedAt",
            table: "GameForumReplies",
            columns: new[] { "PostId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_GameForumReports_GameId_Status_CreatedAt",
            table: "GameForumReports",
            columns: new[] { "GameId", "Status", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_GameForumReports_PostId",
            table: "GameForumReports",
            column: "PostId");

        migrationBuilder.CreateIndex(
            name: "IX_GameForumReports_ReporterUserId",
            table: "GameForumReports",
            column: "ReporterUserId");

        migrationBuilder.CreateIndex(
            name: "IX_GameForumReports_ReviewedByUserId",
            table: "GameForumReports",
            column: "ReviewedByUserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "GameForumReplies");

        migrationBuilder.DropTable(
            name: "GameForumReports");

        migrationBuilder.DropTable(
            name: "GameForumPosts");
    }
}
