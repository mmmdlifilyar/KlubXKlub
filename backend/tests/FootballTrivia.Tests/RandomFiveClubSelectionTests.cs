using FootballTrivia.Application.Games;
using Xunit;

namespace FootballTrivia.Tests;

public sealed class RandomFiveClubSelectionTests
{
    [Fact]
    public void SelectsFiveOnlyWhenEveryPairHasAValidAnswer()
    {
        var ids = Enumerable.Range(1, 6).ToArray();
        var pairs = from a in ids from b in ids where a < b select (a, b);
        var result = RandomFiveClubSelection.TrySelect(ids, pairs, new Random(11));
        Assert.NotNull(result);
        Assert.Equal(5, result!.Count);
    }

    [Fact]
    public void RejectsFiveClubsWhenOnePairCannotBeAnswered()
    {
        var ids = Enumerable.Range(1, 5).ToArray();
        var pairs = from a in ids from b in ids where a < b && (a, b) != (4, 5) select (a, b);
        Assert.Null(RandomFiveClubSelection.TrySelect(ids, pairs, new Random(11)));
    }
}
