using FootballTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FootballTrivia.Infrastructure.Persistence.Migrations;

[DbContext(typeof(FootballTriviaDbContext))]
[Migration("20261209100000_ImageAttributionMetadata")]
public partial class ImageAttributionMetadata : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "LogoAttribution", table: "Clubs", type: "character varying(500)", maxLength: 500, nullable: true);
        migrationBuilder.AddColumn<string>(name: "LogoSourceUrl", table: "Clubs", type: "character varying(2048)", maxLength: 2048, nullable: true);
        migrationBuilder.AddColumn<string>(name: "PhotoAttribution", table: "Players", type: "character varying(500)", maxLength: 500, nullable: true);
        migrationBuilder.AddColumn<string>(name: "PhotoSourceUrl", table: "Players", type: "character varying(2048)", maxLength: 2048, nullable: true);
    }

    protected override void BuildTargetModel(Microsoft.EntityFrameworkCore.ModelBuilder modelBuilder) =>
        FootballTriviaDbContextModelSnapshot.BuildCurrentModel(modelBuilder);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "LogoAttribution", table: "Clubs");
        migrationBuilder.DropColumn(name: "LogoSourceUrl", table: "Clubs");
        migrationBuilder.DropColumn(name: "PhotoAttribution", table: "Players");
        migrationBuilder.DropColumn(name: "PhotoSourceUrl", table: "Players");
    }
}
