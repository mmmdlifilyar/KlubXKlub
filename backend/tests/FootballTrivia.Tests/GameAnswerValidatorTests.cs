using FootballTrivia.Application.Games;
using FootballTrivia.Domain.Entities;
using FootballTrivia.Infrastructure.Games;
using FootballTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FootballTrivia.Tests;

public sealed class GameAnswerValidatorTests
{
    [Fact]
    public async Task ValidateAnswerAsync_ReturnsValid_WhenPlayerPlayedForBothClubs()
    {
        await using var db = CreateDatabase();
        var result = await new GameAnswerValidator(db)
            .ValidateAnswerAsync(1, 2, 10, new HashSet<int>());

        Assert.True(result.IsValid);
        Assert.Equal(10, result.PlayerId);
        Assert.Equal("Test Player", result.PlayerName);
    }

    [Fact]
    public async Task ValidateAnswerAsync_RejectsPreviouslyUsedPlayer()
    {
        await using var db = CreateDatabase();
        var result = await new GameAnswerValidator(db)
            .ValidateAnswerAsync(1, 2, 10, new HashSet<int> { 10 });

        Assert.Equal(AnswerValidationStatus.PlayerAlreadyUsed, result.Status);
    }

    [Fact]
    public async Task ValidateAnswerAsync_RejectsSameClubTwice()
    {
        await using var db = CreateDatabase();
        var result = await new GameAnswerValidator(db)
            .ValidateAnswerAsync(1, 1, 10, new HashSet<int>());

        Assert.Equal(AnswerValidationStatus.ClubsMustBeDifferent, result.Status);
    }

    [Fact]
    public async Task ValidateAnswerAsync_RejectsUnknownClub()
    {
        await using var db = CreateDatabase();
        var result = await new GameAnswerValidator(db)
            .ValidateAnswerAsync(1, 99, 10, new HashSet<int>());

        Assert.Equal(AnswerValidationStatus.ClubNotFound, result.Status);
    }

    [Fact]
    public async Task ValidateAnswerAsync_RejectsUnknownPlayer()
    {
        await using var db = CreateDatabase();
        var result = await new GameAnswerValidator(db)
            .ValidateAnswerAsync(1, 2, 99, new HashSet<int>());

        Assert.Equal(AnswerValidationStatus.PlayerNotFound, result.Status);
    }

    [Fact]
    public async Task ValidateAnswerAsync_RejectsPlayerWhoPlayedForOnlyOneClub()
    {
        await using var db = CreateDatabase();
        db.PlayerClubs.RemoveRange(db.PlayerClubs.Where(x => x.ClubId == 2));
        await db.SaveChangesAsync();

        var result = await new GameAnswerValidator(db)
            .ValidateAnswerAsync(1, 2, 10, new HashSet<int>());

        Assert.Equal(AnswerValidationStatus.PlayerDidNotPlayForBothClubs, result.Status);
    }

    [Fact]
    public async Task ValidateAnswerAsync_RejectsNonSeniorClub()
    {
        await using var db = CreateDatabase();
        db.Clubs.Single(x => x.Id == 2).IsSeniorTeam = false;
        await db.SaveChangesAsync();

        var result = await new GameAnswerValidator(db)
            .ValidateAnswerAsync(1, 2, 10, new HashSet<int>());

        Assert.Equal(AnswerValidationStatus.ClubNotFound, result.Status);
    }

    [Fact]
    public async Task ValidateTextAnswerAsync_AcceptsAccentlessAlias()
    {
        await using var db = CreateDatabase();
        var player = db.Players.Single(x => x.Id == 10);
        player.Name = "Kylian Mbappé";
        player.SearchName = "kylian mbappe";
        player.SearchAliases = "Mbappe";
        await db.SaveChangesAsync();
        var result = await new GameAnswerValidator(db).ValidateTextAnswerAsync(1, 2, "mbappe", new HashSet<int>());
        Assert.True(result.IsValid);
        Assert.Equal(10, result.PlayerId);
    }

    [Fact]
    public async Task ValidateTextAnswerAsync_RejectsAmbiguousSurname()
    {
        await using var db = CreateDatabase();
        db.Players.Add(new Player { Id = 11, Name = "Ronaldo Nazário", SearchName = "ronaldo nazario" });
        db.PlayerClubs.AddRange(new PlayerClub { Id = 103, PlayerId = 11, ClubId = 1 }, new PlayerClub { Id = 104, PlayerId = 11, ClubId = 2 });
        var existing = db.Players.Single(x => x.Id == 10);
        existing.Name = "Cristiano Ronaldo"; existing.SearchName = "cristiano ronaldo";
        db.PlayerAliases.Add(new PlayerAlias { PlayerId = 11, Name = "Ronaldo", NormalizedName = "ronaldo" });
        db.PlayerAliases.Add(new PlayerAlias { PlayerId = 10, Name = "Ronaldo", NormalizedName = "ronaldo" });
        await db.SaveChangesAsync();
        var result = await new GameAnswerValidator(db).ValidateTextAnswerAsync(1, 2, "Ronaldo", new HashSet<int>());
        Assert.Equal(AnswerValidationStatus.AmbiguousAnswer, result.Status);
    }

    private static FootballTriviaDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<FootballTriviaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new FootballTriviaDbContext(options);
        db.Clubs.AddRange(new Club { Id = 1, Name = "Club One" }, new Club { Id = 2, Name = "Club Two" });
        db.Players.Add(new Player { Id = 10, Name = "Test Player" });
        db.PlayerClubs.AddRange(
            new PlayerClub { Id = 101, PlayerId = 10, ClubId = 1 },
            new PlayerClub { Id = 102, PlayerId = 10, ClubId = 2 });
        db.SaveChanges();
        return db;
    }
}
