using FootballTrivia.Application.Games;
using Xunit;

namespace FootballTrivia.Tests;

public sealed class GameModeScoringTests
{
    [Theory]
    [InlineData("Classic", false, true)]
    [InlineData("Random5", false, true)]
    [InlineData("Survival", true, false)]
    [InlineData("GuessPlayerSolo", true, false)]
    [InlineData("GuessPlayer", false, true)]
    public void RegistryDeclaresOnlySupportedPlayFormats(string mode, bool solo, bool multiplayer)
    {
        Assert.Equal(solo, GameRegistry.Find(mode).SupportsSolo);
        Assert.Equal(multiplayer, GameRegistry.Find(mode).SupportsMultiplayer);
        GameRegistry.EnsureAllowed(mode, multiplayer: !solo);
        if (solo != multiplayer)
            Assert.Throws<ArgumentException>(() => GameRegistry.EnsureAllowed(mode, multiplayer: solo));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 5)]
    [InlineData(2, 4)]
    [InlineData(3, 3)]
    [InlineData(5, 1)]
    [InlineData(12, 1)]
    public void GuessPlayerPointsDecreaseAsMoreCareerClubsAreRevealed(int revealedClubs, int expected) =>
        Assert.Equal(expected, GuessPlayerScoring.PointsForRevealedClubs(revealedClubs));

    [Theory]
    [InlineData("ozil", "Mesut Özil")]
    [InlineData("mesut ozil", "Mesut Özil")]
    [InlineData("  LIONEL   MESSI ", "Lionel Messi")]
    public void PlayerAnswerMatcherIgnoresCaseDiacriticsAndWhitespace(string answer, string name) =>
        Assert.True(PlayerAnswerMatcher.Matches(answer, name));

    [Fact]
    public void PlayerAnswerMatcherSupportsAliases()
    {
        Assert.True(PlayerAnswerMatcher.Matches("CR7", "Cristiano Ronaldo", ["Cristiano Ronaldo", "CR7"]));
        Assert.False(PlayerAnswerMatcher.Matches("Ronaldo", "Cristiano Ronaldo", ["CR7"]));
        Assert.True(PlayerAnswerMatcher.Matches("ronaldo", "Cristiano Ronaldo", ["CR7", "Ronaldo"]));
    }

    [Fact]
    public void TopFiveSelectionUsesFlagsAndFallsBackToCanonicalIds()
    {
        var flags = new[] { ("L1", true), ("FR1", true), ("GB1", true), ("ES1", true), ("IT1", true), ("NL1", false) };
        Assert.Equal(5, TopFiveLeagueSelection.Resolve(flags)?.Length);
        var importedWithoutFlags = flags.Select(x => (x.Item1, false));
        Assert.Equal(new[] { "GB1", "ES1", "IT1", "L1", "FR1" }, TopFiveLeagueSelection.Resolve(importedWithoutFlags));
        var wrongFlags = flags.Select(x => (x.Item1, x.Item1 != "GB1"));
        Assert.Equal(new[] { "GB1", "ES1", "IT1", "L1", "FR1" }, TopFiveLeagueSelection.Resolve(wrongFlags));
        Assert.Null(TopFiveLeagueSelection.Resolve([("GB1", false)]));
    }
}
