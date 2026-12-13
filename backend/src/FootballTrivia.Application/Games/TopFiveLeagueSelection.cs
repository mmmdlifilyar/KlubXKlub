namespace FootballTrivia.Application.Games;

public static class TopFiveLeagueSelection
{
    private static readonly string[] CanonicalIds = ["GB1", "ES1", "IT1", "L1", "FR1"];

    public static string[]? Resolve(IEnumerable<(string Id, bool IsTopFive)> leagues)
    {
        var values = leagues.ToArray();
        var available = values.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (CanonicalIds.All(available.Contains)) return CanonicalIds.ToArray();
        var flagged = values.Where(x => x.IsTopFive).Select(x => x.Id).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return flagged.Length == 5 ? flagged : null;
    }
}
