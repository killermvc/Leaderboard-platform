using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leaderboard.Migrations;

/// <inheritdoc />
public partial class _20261223203148_AddPrivateMessaging : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Conversations",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                ParticipantLowId = table.Column<int>(type: "int", nullable: false),
                ParticipantHighId = table.Column<int>(type: "int", nullable: false),
                RequesterId = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                OpeningMessage = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                PendingPairKey = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                AcceptedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                DeclinedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                ClosedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                ClosedByUserId = table.Column<int>(type: "int", nullable: true),
                LastMessageAt = table.Column<DateTime>(type: "datetime(6)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Conversations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Conversations_Users_ClosedByUserId",
                    column: x => x.ClosedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Conversations_Users_ParticipantHighId",
                    column: x => x.ParticipantHighId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Conversations_Users_ParticipantLowId",
                    column: x => x.ParticipantLowId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Conversations_Users_RequesterId",
                    column: x => x.RequesterId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            })
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateTable(
            name: "ConversationMessages",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                ConversationId = table.Column<int>(type: "int", nullable: false),
                SenderId = table.Column<int>(type: "int", nullable: false),
                Content = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ConversationMessages", x => x.Id);
                table.ForeignKey(
                    name: "FK_ConversationMessages_Conversations_ConversationId",
                    column: x => x.ConversationId,
                    principalTable: "Conversations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ConversationMessages_Users_SenderId",
                    column: x => x.SenderId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            })
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateIndex(
            name: "IX_ConversationMessages_ConversationId_CreatedAt_Id",
            table: "ConversationMessages",
            columns: new[] { "ConversationId", "CreatedAt", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_ConversationMessages_SenderId",
            table: "ConversationMessages",
            column: "SenderId");

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_ClosedByUserId",
            table: "Conversations",
            column: "ClosedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_ParticipantHighId",
            table: "Conversations",
            column: "ParticipantHighId");

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_ParticipantLowId_ParticipantHighId_ClosedAt",
            table: "Conversations",
            columns: new[] { "ParticipantLowId", "ParticipantHighId", "ClosedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_ParticipantLowId_ParticipantHighId_Status",
            table: "Conversations",
            columns: new[] { "ParticipantLowId", "ParticipantHighId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_PendingPairKey",
            table: "Conversations",
            column: "PendingPairKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_RequesterId",
            table: "Conversations",
            column: "RequesterId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ConversationMessages");

        migrationBuilder.DropTable(
            name: "Conversations");
    }
}
