using FootballTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FootballTrivia.Infrastructure.Persistence.Migrations;

[DbContext(typeof(FootballTriviaDbContext))]
[Migration("20261209103000_PlayerAliasSearchIndex")]
public partial class PlayerAliasSearchIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
        "CREATE INDEX IF NOT EXISTS \"IX_Players_SearchAliases_Trgm\" ON \"Players\" USING gin (\"SearchAliases\" gin_trgm_ops) WHERE \"SearchAliases\" IS NOT NULL AND \"SearchAliases\" <> '';");

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
        "DROP INDEX IF EXISTS \"IX_Players_SearchAliases_Trgm\";");
}
