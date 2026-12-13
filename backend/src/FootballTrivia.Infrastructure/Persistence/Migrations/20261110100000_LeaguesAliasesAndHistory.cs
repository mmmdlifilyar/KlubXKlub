using FootballTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FootballTrivia.Infrastructure.Persistence.Migrations;

[DbContext(typeof(FootballTriviaDbContext))]
[Migration("20261110100000_LeaguesAliasesAndHistory")]
public partial class LeaguesAliasesAndHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent; CREATE EXTENSION IF NOT EXISTS pg_trgm;");
        migrationBuilder.CreateTable("Leagues", table => new
        {
            Id = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
            SourceId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
            Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
            Country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
            IsTopFive = table.Column<bool>(type: "boolean", nullable: false)
        }, constraints: table => table.PrimaryKey("PK_Leagues", x => x.Id));

        migrationBuilder.AddColumn<string>("LeagueId", "Clubs", type: "character varying(16)", maxLength: 16, nullable: true);
        migrationBuilder.AddColumn<string>("SearchName", "Clubs", type: "character varying(256)", maxLength: 256, nullable: false, defaultValue: "");
        migrationBuilder.AddColumn<string>("SearchName", "Players", type: "character varying(256)", maxLength: 256, nullable: false, defaultValue: "");
        migrationBuilder.Sql("UPDATE \"Clubs\" SET \"SearchName\" = trim(regexp_replace(lower(unaccent(\"Name\")), '[^[:alnum:]]+', ' ', 'g')); UPDATE \"Players\" SET \"SearchName\" = trim(regexp_replace(lower(unaccent(\"Name\")), '[^[:alnum:]]+', ' ', 'g'));");

        migrationBuilder.CreateTable("ClubAliases", table => new
        {
            Id = table.Column<int>(type: "integer", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
            ClubId = table.Column<int>(type: "integer", nullable: false),
            Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
            NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_ClubAliases", x => x.Id);
            table.ForeignKey("FK_ClubAliases_Clubs_ClubId", x => x.ClubId, "Clubs", "Id", onDelete: ReferentialAction.Cascade);
        });
        migrationBuilder.CreateTable("PlayerAliases", table => new
        {
            Id = table.Column<int>(type: "integer", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
            PlayerId = table.Column<int>(type: "integer", nullable: false),
            Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
            NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_PlayerAliases", x => x.Id);
            table.ForeignKey("FK_PlayerAliases_Players_PlayerId", x => x.PlayerId, "Players", "Id", onDelete: ReferentialAction.Cascade);
        });
        migrationBuilder.CreateTable("GameHistories", table => new
        {
            Id = table.Column<long>(type: "bigint", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
            RoomCode = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
            Player1UserId = table.Column<string>(type: "text", nullable: false),
            Player2UserId = table.Column<string>(type: "text", nullable: false),
            CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            Mode = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
            LeagueFilterJson = table.Column<string>(type: "jsonb", nullable: false),
            Player1Score = table.Column<int>(type: "integer", nullable: false),
            Player2Score = table.Column<int>(type: "integer", nullable: false),
            WinnerSlot = table.Column<int>(type: "integer", nullable: true),
            RoundsJson = table.Column<string>(type: "jsonb", nullable: false)
        }, constraints: table => table.PrimaryKey("PK_GameHistories", x => x.Id));

        migrationBuilder.InsertData("Leagues", new[] { "Id", "Name", "Country", "IsTopFive" }, new object[,]
        {
            { "GB1", "Premier League", "İngiltərə", true }, { "ES1", "La Liga", "İspaniya", true },
            { "IT1", "Serie A", "İtaliya", true }, { "L1", "Bundesliga", "Almaniya", true },
            { "FR1", "Ligue 1", "Fransa", true }
        });
        migrationBuilder.CreateIndex("IX_Clubs_LeagueId", "Clubs", "LeagueId");
        migrationBuilder.CreateIndex("IX_Clubs_SearchName", "Clubs", "SearchName");
        migrationBuilder.CreateIndex("IX_Leagues_IsTopFive", "Leagues", "IsTopFive");
        migrationBuilder.CreateIndex("IX_Leagues_Name", "Leagues", "Name");
        migrationBuilder.CreateIndex("IX_Leagues_SourceId", "Leagues", "SourceId", unique: true);
        migrationBuilder.CreateIndex("IX_ClubAliases_NormalizedName", "ClubAliases", "NormalizedName");
        migrationBuilder.CreateIndex("IX_ClubAliases_ClubId_NormalizedName", "ClubAliases", new[] { "ClubId", "NormalizedName" }, unique: true);
        migrationBuilder.CreateIndex("IX_PlayerAliases_NormalizedName", "PlayerAliases", "NormalizedName");
        migrationBuilder.CreateIndex("IX_PlayerAliases_PlayerId_NormalizedName", "PlayerAliases", new[] { "PlayerId", "NormalizedName" }, unique: true);
        migrationBuilder.CreateIndex("IX_Players_SearchName", "Players", "SearchName");
        migrationBuilder.CreateIndex("IX_GameHistories_Player1UserId_CreatedAt", "GameHistories", new[] { "Player1UserId", "CreatedAt" });
        migrationBuilder.CreateIndex("IX_GameHistories_Player2UserId_CreatedAt", "GameHistories", new[] { "Player2UserId", "CreatedAt" });
        migrationBuilder.CreateIndex("IX_GameHistories_Player1UserId_Player2UserId", "GameHistories", new[] { "Player1UserId", "Player2UserId" });
        migrationBuilder.AddForeignKey("FK_GameHistories_AspNetUsers_Player1UserId", "GameHistories", "Player1UserId", "AspNetUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
        migrationBuilder.AddForeignKey("FK_GameHistories_AspNetUsers_Player2UserId", "GameHistories", "Player2UserId", "AspNetUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
        migrationBuilder.AddForeignKey("FK_Clubs_Leagues_LeagueId", "Clubs", "LeagueId", "Leagues", principalColumn: "Id", onDelete: ReferentialAction.SetNull);
        migrationBuilder.Sql("CREATE INDEX \"IX_Clubs_SearchName_Trgm\" ON \"Clubs\" USING gin (\"SearchName\" gin_trgm_ops); CREATE INDEX \"IX_Players_SearchName_Trgm\" ON \"Players\" USING gin (\"SearchName\" gin_trgm_ops); CREATE INDEX \"IX_ClubAliases_NormalizedName_Trgm\" ON \"ClubAliases\" USING gin (\"NormalizedName\" gin_trgm_ops); CREATE INDEX \"IX_PlayerAliases_NormalizedName_Trgm\" ON \"PlayerAliases\" USING gin (\"NormalizedName\" gin_trgm_ops);");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) =>
        FootballTriviaDbContextModelSnapshot.BuildCurrentModel(modelBuilder);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Clubs_SearchName_Trgm\"; DROP INDEX IF EXISTS \"IX_Players_SearchName_Trgm\"; DROP INDEX IF EXISTS \"IX_ClubAliases_NormalizedName_Trgm\"; DROP INDEX IF EXISTS \"IX_PlayerAliases_NormalizedName_Trgm\";");
        migrationBuilder.DropForeignKey("FK_Clubs_Leagues_LeagueId", "Clubs");
        migrationBuilder.DropTable("GameHistories");
        migrationBuilder.DropTable("ClubAliases");
        migrationBuilder.DropTable("PlayerAliases");
        migrationBuilder.DropTable("Leagues");
        migrationBuilder.DropColumn("LeagueId", "Clubs");
        migrationBuilder.DropColumn("SearchName", "Clubs");
        migrationBuilder.DropColumn("SearchName", "Players");
    }
}
