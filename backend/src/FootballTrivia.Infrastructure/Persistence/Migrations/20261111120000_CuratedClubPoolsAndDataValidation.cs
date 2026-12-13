using FootballTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FootballTrivia.Infrastructure.Persistence.Migrations;

[DbContext(typeof(FootballTriviaDbContext))]
[Migration("20261111120000_CuratedClubPoolsAndDataValidation")]
public partial class CuratedClubPoolsAndDataValidation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "Rank", table: "Leagues", type: "integer", nullable: true);
        migrationBuilder.AddColumn<bool>(name: "IsTopClub", table: "Clubs", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<int>(name: "TopClubOrder", table: "Clubs", type: "integer", nullable: true);
        migrationBuilder.AddCheckConstraint(name: "CK_Clubs_Name_NotBlank", table: "Clubs", sql: "length(trim(\"Name\")) > 0");
        migrationBuilder.AddCheckConstraint(name: "CK_Clubs_TopClubOrder", table: "Clubs",
            sql: "\"TopClubOrder\" IS NULL OR (\"IsTopClub\" = TRUE AND \"TopClubOrder\" > 0)");
        migrationBuilder.CreateIndex(name: "IX_Clubs_IsTopClub_TopClubOrder", table: "Clubs", columns: new[] { "IsTopClub", "TopClubOrder" });
        migrationBuilder.CreateIndex(name: "IX_Leagues_Rank", table: "Leagues", column: "Rank");

        // Keep the source row and all career relations; only remove this placeholder from gameplay.
        migrationBuilder.Sql("UPDATE \"Clubs\" SET \"IsSeniorTeam\" = FALSE WHERE lower(trim(\"Name\")) = 'unknown' OR trim(\"Name\") = '';");
        migrationBuilder.Sql("""
            UPDATE "Leagues" SET
                "Rank" = CASE "Id"
                    WHEN 'GB1' THEN 1 WHEN 'ES1' THEN 2 WHEN 'IT1' THEN 3 WHEN 'L1' THEN 4 WHEN 'FR1' THEN 5
                    WHEN 'PO1' THEN 6 WHEN 'NL1' THEN 7 WHEN 'BE1' THEN 8 WHEN 'TR1' THEN 9 WHEN 'SA1' THEN 10
                    ELSE NULL END,
                "Name" = CASE "Id"
                    WHEN 'GB1' THEN 'Premier League' WHEN 'ES1' THEN 'La Liga' WHEN 'IT1' THEN 'Serie A'
                    WHEN 'L1' THEN 'Bundesliga' WHEN 'FR1' THEN 'Ligue 1' WHEN 'PO1' THEN 'Primeira Liga'
                    WHEN 'NL1' THEN 'Eredivisie' WHEN 'BE1' THEN 'Belgian Pro League' WHEN 'TR1' THEN 'Süper Lig'
                    WHEN 'SA1' THEN 'Saudi Pro League' ELSE "Name" END,
                "Country" = CASE "Id"
                    WHEN 'GB1' THEN 'England' WHEN 'ES1' THEN 'Spain' WHEN 'IT1' THEN 'Italy'
                    WHEN 'L1' THEN 'Germany' WHEN 'FR1' THEN 'France' WHEN 'PO1' THEN 'Portugal'
                    WHEN 'NL1' THEN 'Netherlands' WHEN 'BE1' THEN 'Belgium' WHEN 'TR1' THEN 'Türkiye'
                    WHEN 'SA1' THEN 'Saudi Arabia' ELSE "Country" END,
                "IsTopFive" = "Id" IN ('GB1','ES1','IT1','L1','FR1');
            """);

        // Curated once by maintainers, independent of current table standings or career coverage.
        migrationBuilder.Sql("UPDATE \"Clubs\" SET \"IsTopClub\" = FALSE, \"TopClubOrder\" = NULL;");
        migrationBuilder.Sql("""
            UPDATE "Clubs" SET "IsTopClub" = TRUE, "TopClubOrder" = CASE "Id"
                WHEN 281 THEN 1 WHEN 11 THEN 2 WHEN 631 THEN 3 WHEN 31 THEN 4 WHEN 985 THEN 5 WHEN 148 THEN 6
                WHEN 418 THEN 1 WHEN 131 THEN 2 WHEN 13 THEN 3 WHEN 681 THEN 4 WHEN 621 THEN 5 WHEN 1049 THEN 6
                WHEN 46 THEN 1 WHEN 5 THEN 2 WHEN 506 THEN 3 WHEN 6195 THEN 4 WHEN 800 THEN 5 WHEN 1025 THEN 6
                WHEN 27 THEN 1 WHEN 15 THEN 2 WHEN 16 THEN 3 WHEN 23826 THEN 4 WHEN 24 THEN 5 WHEN 79 THEN 6
                WHEN 583 THEN 1 WHEN 162 THEN 2 WHEN 1041 THEN 3 WHEN 244 THEN 4 WHEN 1082 THEN 5 WHEN 417 THEN 6
                WHEN 294 THEN 1 WHEN 336 THEN 2 WHEN 720 THEN 3
                WHEN 383 THEN 1 WHEN 234 THEN 2 WHEN 610 THEN 3
                WHEN 2282 THEN 1 WHEN 1184 THEN 2 WHEN 58 THEN 3
                WHEN 36 THEN 1 WHEN 141 THEN 2 WHEN 114 THEN 3
                WHEN 1114 THEN 1 WHEN 18544 THEN 2 WHEN 8023 THEN 3
                ELSE NULL END
            WHERE "Id" IN (281,11,631,31,985,148,418,131,13,681,621,1049,46,5,506,6195,800,1025,
                27,15,16,23826,24,79,583,162,1041,244,1082,417,294,336,720,383,234,610,
                2282,1184,58,36,141,114,1114,18544,8023)
              AND "IsSeniorTeam" = TRUE;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_Clubs_IsTopClub_TopClubOrder", table: "Clubs");
        migrationBuilder.DropIndex(name: "IX_Leagues_Rank", table: "Leagues");
        migrationBuilder.DropCheckConstraint(name: "CK_Clubs_Name_NotBlank", table: "Clubs");
        migrationBuilder.DropCheckConstraint(name: "CK_Clubs_TopClubOrder", table: "Clubs");
        migrationBuilder.DropColumn(name: "IsTopClub", table: "Clubs");
        migrationBuilder.DropColumn(name: "TopClubOrder", table: "Clubs");
        migrationBuilder.DropColumn(name: "Rank", table: "Leagues");
    }
}
