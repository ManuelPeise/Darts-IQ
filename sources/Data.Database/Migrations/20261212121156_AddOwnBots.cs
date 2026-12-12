using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Data.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddOwnBots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "BotId",
                table: "game_participants",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "bots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    OwnerUserId = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    BaseBotKey = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    ProfileJson = table.Column<string>(type: "longtext", nullable: false),
                    ProfileVersion = table.Column<int>(type: "int", nullable: false),
                    CreatedBy = table.Column<string>(type: "longtext", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<string>(type: "longtext", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_bots_users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_game_participants_BotId",
                table: "game_participants",
                column: "BotId");

            migrationBuilder.CreateIndex(
                name: "IX_bots_OwnerUserId",
                table: "bots",
                column: "OwnerUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_game_participants_bots_BotId",
                table: "game_participants",
                column: "BotId",
                principalTable: "bots",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_game_participants_bots_BotId",
                table: "game_participants");

            migrationBuilder.DropTable(
                name: "bots");

            migrationBuilder.DropIndex(
                name: "IX_game_participants_BotId",
                table: "game_participants");

            migrationBuilder.DropColumn(
                name: "BotId",
                table: "game_participants");
        }
    }
}
