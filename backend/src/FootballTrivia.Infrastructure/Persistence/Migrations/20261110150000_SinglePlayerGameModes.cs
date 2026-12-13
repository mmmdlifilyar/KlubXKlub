using FootballTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FootballTrivia.Infrastructure.Persistence.Migrations;

[DbContext(typeof(FootballTriviaDbContext))]
[Migration("20261110150000_SinglePlayerGameModes")]
public partial class SinglePlayerGameModes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE \"Leagues\" SET \"IsTopFive\" = (\"Id\" IN ('GB1', 'ES1', 'IT1', 'L1', 'FR1'));");
        migrationBuilder.CreateTable("HighScores", table => new
        {
            UserId = table.Column<string>(type: "text", nullable: false),
            Mode = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
            Score = table.Column<int>(type: "integer", nullable: false),
            AchievedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_HighScores", x => new { x.UserId, x.Mode });
            table.ForeignKey("FK_HighScores_AspNetUsers_UserId", x => x.UserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Cascade);
        });

        migrationBuilder.CreateTable("GameResults", table => new
        {
            Id = table.Column<long>(type: "bigint", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
            UserId = table.Column<string>(type: "text", nullable: true),
            Mode = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
            Score = table.Column<int>(type: "integer", nullable: false),
            RoundsPlayed = table.Column<int>(type: "integer", nullable: false),
            CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_GameResults", x => x.Id);
            table.ForeignKey("FK_GameResults_AspNetUsers_UserId", x => x.UserId, "AspNetUsers", "Id", onDelete: ReferentialAction.SetNull);
        });

        migrationBuilder.CreateIndex("IX_HighScores_Mode_Score_AchievedAt", "HighScores", new[] { "Mode", "Score", "AchievedAt" });
        migrationBuilder.CreateIndex("IX_GameResults_UserId_Mode_CreatedAt", "GameResults", new[] { "UserId", "Mode", "CreatedAt" });
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) =>
        FootballTriviaDbContextModelSnapshot.BuildCurrentModel(modelBuilder);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("GameResults");
        migrationBuilder.DropTable("HighScores");
    }
}
