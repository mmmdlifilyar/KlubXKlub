namespace FootballTrivia.Application.Games;

public static class RandomFiveClubSelection
{
    public static IReadOnlyList<int>? TrySelect(IEnumerable<int> clubIds,
        IEnumerable<(int ClubA, int ClubB)> validPairs, Random? random = null)
    {
        random ??= Random.Shared;
        var candidates = clubIds.Distinct().OrderBy(_ => random.Next()).ToArray();
        var edges = validPairs.Select(x => (Math.Min(x.ClubA, x.ClubB), Math.Max(x.ClubA, x.ClubB))).ToHashSet();
        var chosen = new List<int>(5);
        var visited = 0;
        bool Search(int index)
        {
            if (chosen.Count == 5) return true;
            if (candidates.Length - index < 5 - chosen.Count || visited++ > 200_000) return false;
            for (var i = index; i < candidates.Length; i++)
            {
                var id = candidates[i];
                if (!chosen.All(other => edges.Contains((Math.Min(other, id), Math.Max(other, id))))) continue;
                chosen.Add(id);
                if (Search(i + 1)) return true;
                chosen.RemoveAt(chosen.Count - 1);
            }
            return false;
        }
        return Search(0) ? chosen.ToArray() : null;
    }
}
