using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Data.Database.Migrations
{
    /// <summary>
    /// Nur Daten: "Lokal" (0) und "Online" (1) werden zum Bereich "Spielen" (Match = 0) zusammengeführt
    /// (siehe docs/play-concept.md). Training (2) bleibt. Das Schema ändert sich nicht.
    /// </summary>
    [DbContext(typeof(DartIqContext))]
    [Migration("20261211120000_UnifyGameKinds")]
    public partial class UnifyGameKinds : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE games SET Kind = 0 WHERE Kind = 1;");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nicht umkehrbar: welche Spiele vorher "Online" waren, ist nicht mehr bekannt.
        }
    }
}
