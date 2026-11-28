using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leaderboard.Migrations;

/// <inheritdoc />
public partial class _20261128223018_AddPlatformRelationships : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "FriendRequests",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                SenderUserId = table.Column<int>(type: "int", nullable: false),
                RecipientUserId = table.Column<int>(type: "int", nullable: false),
                SentAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FriendRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_FriendRequests_Users_RecipientUserId",
                    column: x => x.RecipientUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_FriendRequests_Users_SenderUserId",
                    column: x => x.SenderUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            })
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateTable(
            name: "Friendships",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                UserId1 = table.Column<int>(type: "int", nullable: false),
                UserId2 = table.Column<int>(type: "int", nullable: false),
                AcceptedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Friendships", x => x.Id);
                table.ForeignKey(
                    name: "FK_Friendships_Users_UserId1",
                    column: x => x.UserId1,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Friendships_Users_UserId2",
                    column: x => x.UserId2,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            })
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateTable(
            name: "UserBlocks",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                BlockerUserId = table.Column<int>(type: "int", nullable: false),
                BlockedUserId = table.Column<int>(type: "int", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserBlocks", x => x.Id);
                table.ForeignKey(
                    name: "FK_UserBlocks_Users_BlockedUserId",
                    column: x => x.BlockedUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_UserBlocks_Users_BlockerUserId",
                    column: x => x.BlockerUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            })
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateIndex(
            name: "IX_FriendRequests_RecipientUserId",
            table: "FriendRequests",
            column: "RecipientUserId");

        migrationBuilder.CreateIndex(
            name: "IX_FriendRequests_SenderUserId_RecipientUserId",
            table: "FriendRequests",
            columns: new[] { "SenderUserId", "RecipientUserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Friendships_UserId1_UserId2",
            table: "Friendships",
            columns: new[] { "UserId1", "UserId2" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Friendships_UserId2",
            table: "Friendships",
            column: "UserId2");

        migrationBuilder.CreateIndex(
            name: "IX_UserBlocks_BlockedUserId",
            table: "UserBlocks",
            column: "BlockedUserId");

        migrationBuilder.CreateIndex(
            name: "IX_UserBlocks_BlockerUserId_BlockedUserId",
            table: "UserBlocks",
            columns: new[] { "BlockerUserId", "BlockedUserId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "FriendRequests");

        migrationBuilder.DropTable(
            name: "Friendships");

        migrationBuilder.DropTable(
            name: "UserBlocks");
    }
}
