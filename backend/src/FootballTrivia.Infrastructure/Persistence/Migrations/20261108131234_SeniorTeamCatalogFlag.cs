using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FootballTrivia.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeniorTeamCatalogFlag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsSeniorTeam",
                table: "Clubs",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.Sql("""
                UPDATE "Clubs"
                SET "IsSeniorTeam" = false
                WHERE "Name" ~* $pattern$(^|[^[:alnum:]])(U[[:space:]-]?(15|16|17|18|19|20|21|23)|Under[[:space:]-]?(15|16|17|18|19|20|21|23))([^[:alnum:]]|$)|(^|[^[:alnum:]])(youth|academy|reserves?)([^[:alnum:]]|$)|(^|[^[:alnum:]])(II|III|B|C)([[:space:]]+team)?[[:space:]]*$|(^|[^[:alnum:]])B[-[:space:]]team([^[:alnum:]]|$)|(^|[^[:alnum:]])Jong[[:space:]]+[[:alpha:]]+|(^|[^[:alnum:]])(Real Madrid Castilla|Barcelona Atl[eè]tic|Atl[eé]tico Madrileñ[oa]|Bilbao Athletic|Celta Fortuna|Real Betis Deportivo|Juventus Next Gen)([^[:alnum:]]|$)$pattern$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsSeniorTeam",
                table: "Clubs");
        }
    }
}
