using FootballTrivia.Domain.Entities;
using FootballTrivia.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace FootballTrivia.Infrastructure.Persistence;

public sealed class FootballTriviaDbContext(DbContextOptions<FootballTriviaDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Player> Players => Set<Player>();
    public DbSet<Club> Clubs => Set<Club>();
    public DbSet<PlayerClub> PlayerClubs => Set<PlayerClub>();
    public DbSet<Friendship> Friendships => Set<Friendship>();
    public DbSet<League> Leagues => Set<League>();
    public DbSet<ClubAlias> ClubAliases => Set<ClubAlias>();
    public DbSet<PlayerAlias> PlayerAliases => Set<PlayerAlias>();
    public DbSet<GameHistory> GameHistories => Set<GameHistory>();
    public DbSet<HighScore> HighScores => Set<HighScore>();
    public DbSet<GameResult> GameResults => Set<GameResult>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(x => x.DisplayName).HasMaxLength(80).IsRequired();
            entity.HasIndex(x => x.DisplayName);
        });

        modelBuilder.Entity<Player>(entity =>
        {
            entity.ToTable("Players");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Nationality).HasMaxLength(100);
            entity.Property(x => x.PhotoUrl).HasMaxLength(2048);
            entity.Property(x => x.PhotoAttribution).HasMaxLength(500);
            entity.Property(x => x.PhotoSourceUrl).HasMaxLength(2048);
            entity.Property(x => x.SearchAliases).HasMaxLength(500);
            entity.Property(x => x.SearchName).HasMaxLength(256).IsRequired();
            entity.HasIndex(x => x.Name);
            entity.HasIndex(x => x.SearchName);
        });

        modelBuilder.Entity<Club>(entity =>
        {
            entity.ToTable("Clubs", table =>
            {
                table.HasCheckConstraint("CK_Clubs_Name_NotBlank", "length(trim(\"Name\")) > 0");
                table.HasCheckConstraint("CK_Clubs_TopClubOrder",
                    "\"TopClubOrder\" IS NULL OR (\"IsTopClub\" = TRUE AND \"TopClubOrder\" > 0)");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.LogoUrl).HasMaxLength(2048);
            entity.Property(x => x.LogoAttribution).HasMaxLength(500);
            entity.Property(x => x.LogoSourceUrl).HasMaxLength(2048);
            entity.Property(x => x.Country).HasMaxLength(100);
            entity.Property(x => x.IsSeniorTeam).HasDefaultValue(true);
            entity.Property(x => x.IsTopClub).HasDefaultValue(false);
            entity.Property(x => x.SearchName).HasMaxLength(256).IsRequired();
            entity.Property(x => x.LeagueId).HasMaxLength(16);
            entity.HasIndex(x => new { x.IsTopClub, x.TopClubOrder });
            entity.HasIndex(x => x.Name);
            entity.HasIndex(x => x.SearchName);
            entity.HasIndex(x => x.LeagueId);
            entity.HasOne(x => x.League).WithMany(x => x.Clubs).HasForeignKey(x => x.LeagueId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<PlayerClub>(entity =>
        {
            entity.ToTable("PlayerClubs", table => table.HasCheckConstraint(
                "CK_PlayerClubs_Years", "\"FromYear\" IS NULL OR \"ToYear\" IS NULL OR \"FromYear\" <= \"ToYear\""));
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.PlayerId, x.ClubId, x.FromYear, x.ToYear }).IsUnique();
            entity.HasOne(x => x.Player).WithMany(x => x.Clubs)
                .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Club).WithMany(x => x.Players)
                .HasForeignKey(x => x.ClubId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.ClubId, x.PlayerId });
        });

        modelBuilder.Entity<Friendship>(entity =>
        {
            entity.ToTable("Friendships", table => table.HasCheckConstraint(
                "CK_Friendships_DifferentUsers", "\"UserLowId\" <> \"UserHighId\""));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            entity.HasIndex(x => new { x.UserLowId, x.UserHighId }).IsUnique();
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserLowId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserHighId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<League>(entity =>
        {
            entity.ToTable("Leagues");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasMaxLength(16);
            entity.Property(x => x.SourceId).HasMaxLength(32);
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Country).HasMaxLength(100).IsRequired();
            entity.HasIndex(x => x.Name);
            entity.HasIndex(x => x.IsTopFive);
            entity.HasIndex(x => x.Rank);
            entity.HasIndex(x => x.SourceId).IsUnique();
        });

        modelBuilder.Entity<ClubAlias>(entity =>
        {
            entity.ToTable("ClubAliases");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.NormalizedName).HasMaxLength(256).IsRequired();
            entity.HasIndex(x => x.NormalizedName);
            entity.HasIndex(x => new { x.ClubId, x.NormalizedName }).IsUnique();
            entity.HasOne(x => x.Club).WithMany().HasForeignKey(x => x.ClubId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlayerAlias>(entity =>
        {
            entity.ToTable("PlayerAliases");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.NormalizedName).HasMaxLength(256).IsRequired();
            entity.HasIndex(x => x.NormalizedName);
            entity.HasIndex(x => new { x.PlayerId, x.NormalizedName }).IsUnique();
            entity.HasOne(x => x.Player).WithMany().HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<GameHistory>(entity =>
        {
            entity.ToTable("GameHistories");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RoomCode).HasMaxLength(6).IsRequired();
            entity.Property(x => x.Player1UserId).IsRequired();
            entity.Property(x => x.Player2UserId).IsRequired();
            entity.Property(x => x.Mode).HasMaxLength(24).IsRequired();
            entity.Property(x => x.LeagueFilterJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.RoundsJson).HasColumnType("jsonb").IsRequired();
            entity.HasIndex(x => new { x.Player1UserId, x.CreatedAt });
            entity.HasIndex(x => new { x.Player2UserId, x.CreatedAt });
            entity.HasIndex(x => new { x.Player1UserId, x.Player2UserId });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.Player1UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.Player2UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HighScore>(entity =>
        {
            entity.ToTable("HighScores");
            entity.HasKey(x => new { x.UserId, x.Mode });
            entity.Property(x => x.Mode).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Score).IsRequired();
            entity.HasIndex(x => new { x.Mode, x.Score, x.AchievedAt });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<GameResult>(entity =>
        {
            entity.ToTable("GameResults");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Mode).HasMaxLength(24).IsRequired();
            entity.HasIndex(x => new { x.UserId, x.Mode, x.CreatedAt });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}
