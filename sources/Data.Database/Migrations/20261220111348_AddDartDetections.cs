using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Data.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddDartDetections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ActiveGameId",
                table: "input_devices",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ConfirmedThroughSequence",
                table: "games",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "board_visits",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    DeviceId = table.Column<long>(type: "bigint", nullable: true),
                    RoundId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    PulledAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    GameId = table.Column<long>(type: "bigint", nullable: true),
                    ParticipantId = table.Column<long>(type: "bigint", nullable: true),
                    AfterSequence = table.Column<long>(type: "bigint", nullable: false),
                    MissingDarts = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    CreatedBy = table.Column<string>(type: "longtext", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<string>(type: "longtext", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_board_visits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_board_visits_games_GameId",
                        column: x => x.GameId,
                        principalTable: "games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_board_visits_input_devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "input_devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "dart_detections",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    VisitId = table.Column<long>(type: "bigint", nullable: false),
                    ThrowId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false),
                    DetectedSegment = table.Column<int>(type: "int", nullable: true),
                    DetectedMultiplier = table.Column<int>(type: "int", nullable: true),
                    Segment = table.Column<int>(type: "int", nullable: false),
                    Multiplier = table.Column<int>(type: "int", nullable: false),
                    IsEstimated = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsLate = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsRemoved = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CorrectedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PositionXMm = table.Column<double>(type: "double", nullable: true),
                    PositionYMm = table.Column<double>(type: "double", nullable: true),
                    Outcome = table.Column<int>(type: "int", nullable: false),
                    BookedThrowId = table.Column<Guid>(type: "char(36)", nullable: true),
                    CreatedBy = table.Column<string>(type: "longtext", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<string>(type: "longtext", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dart_detections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_dart_detections_board_visits_VisitId",
                        column: x => x.VisitId,
                        principalTable: "board_visits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_board_visits_DeviceId_RoundId",
                table: "board_visits",
                columns: new[] { "DeviceId", "RoundId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_board_visits_GameId_Status",
                table: "board_visits",
                columns: new[] { "GameId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_dart_detections_BookedThrowId",
                table: "dart_detections",
                column: "BookedThrowId");

            migrationBuilder.CreateIndex(
                name: "IX_dart_detections_ThrowId",
                table: "dart_detections",
                column: "ThrowId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_dart_detections_VisitId",
                table: "dart_detections",
                column: "VisitId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "dart_detections");

            migrationBuilder.DropTable(
                name: "board_visits");

            migrationBuilder.DropColumn(
                name: "ActiveGameId",
                table: "input_devices");

            migrationBuilder.DropColumn(
                name: "ConfirmedThroughSequence",
                table: "games");
        }
    }
}
