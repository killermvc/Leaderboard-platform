using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leaderboard.Migrations;

/// <inheritdoc />
public partial class ScopeApiKeysToLeaderboards : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ApiKeyLeaderboards",
            columns: table => new
            {
                ApiKeyId = table.Column<int>(type: "int", nullable: false),
                LeaderboardsId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApiKeyLeaderboards", x => new { x.ApiKeyId, x.LeaderboardsId });
                table.ForeignKey(
                    name: "FK_ApiKeyLeaderboards_ApiKeys_ApiKeyId",
                    column: x => x.ApiKeyId,
                    principalTable: "ApiKeys",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ApiKeyLeaderboards_Leaderboards_LeaderboardsId",
                    column: x => x.LeaderboardsId,
                    principalTable: "Leaderboards",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            })
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateIndex(
            name: "IX_ApiKeyLeaderboards_LeaderboardsId",
            table: "ApiKeyLeaderboards",
            column: "LeaderboardsId");

        migrationBuilder.Sql("""
            INSERT INTO `ApiKeyLeaderboards` (`ApiKeyId`, `LeaderboardsId`)
            SELECT `ApiKeys`.`Id`, `Leaderboards`.`Id`
            FROM `ApiKeys`
            INNER JOIN `Leaderboards` ON `Leaderboards`.`GameId` = `ApiKeys`.`GameId`;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ApiKeyLeaderboards");
    }
}
