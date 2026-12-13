using FootballTrivia.Application.Catalog;
using Xunit;

namespace FootballTrivia.Tests;

public sealed class SearchNameNormalizerTests
{
    [Theory]
    [InlineData("Atlético de Madrid", "atletico de madrid")]
    [InlineData("Mbappé", "mbappe")]
    [InlineData("Özil", "ozil")]
    [InlineData("Bodø/Glimt", "bodo glimt")]
    [InlineData("Fenerbahçe", "fenerbahce")]
    [InlineData("Beşiktaş", "besiktas")]
    [InlineData("Sporting Lisbon", "sporting lisbon")]
    public void Normalize_RemovesAccentsAndSeparators(string input, string expected) =>
        Assert.Equal(expected, SearchNameNormalizer.Normalize(input));

    [Theory]
    [InlineData("atletico madrid", "Atlético de Madrid", 400)]
    [InlineData("Mbappe", "Kylian Mbappé", 400)]
    [InlineData("Haaland", "Erling Haaland", 400)]
    [InlineData("Bodo Glimt", "Bodø/Glimt", 600)]
    [InlineData("Fenerbahce", "Fenerbahçe", 600)]
    [InlineData("Besiktas", "Beşiktaş", 600)]
    [InlineData("Sporting Lisbon", "Sporting CP", 600)]
    [InlineData("Man Utd", "Manchester United", 600)]
    [InlineData("cristiano ronldo", "Cristiano Ronaldo", 100)]
    [InlineData("cristano ronldo", "Cristiano Ronaldo", 100)]
    public void Rank_OrdersAliasAndFuzzyMatches(string query, string name, int expected)
    {
        var aliases = query == "Sporting Lisbon" || query == "Man Utd" ? new[] { query } : null;
        Assert.Equal(expected, SearchNameNormalizer.Rank(query, name, aliases));
    }
}
