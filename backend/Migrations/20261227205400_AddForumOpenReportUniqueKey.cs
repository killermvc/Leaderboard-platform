using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leaderboard.Migrations;

/// <inheritdoc />
public partial class _20261227205400_AddForumOpenReportUniqueKey : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "OpenTargetKey",
            table: "GameForumReports",
            type: "varchar(64)",
            maxLength: 64,
            nullable: true)
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateIndex(
            name: "IX_GameForumReports_OpenTargetKey",
            table: "GameForumReports",
            column: "OpenTargetKey",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_GameForumReports_OpenTargetKey",
            table: "GameForumReports");

        migrationBuilder.DropColumn(
            name: "OpenTargetKey",
            table: "GameForumReports");
    }
}
