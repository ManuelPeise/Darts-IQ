using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Data.Database.Migrations
{
    /// <summary>
    /// Nur Daten: Bestehende Spiele in Trainingsmodi (Around the Clock = 2, Bob's 27 = 3, Segment-Training = 4)
    /// bekommen den neuen Bereich Training (Kind = 2). Das Schema ändert sich nicht (Kind ist bereits int).
    /// </summary>
    [DbContext(typeof(DartIqContext))]
    [Migration("20261209221500_SetTrainingGameKind")]
    public partial class SetTrainingGameKind : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE games SET Kind = 2 WHERE Kind = 0 AND Mode IN (2, 3, 4);");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE games SET Kind = 0 WHERE Kind = 2;");
        }
    }
}
