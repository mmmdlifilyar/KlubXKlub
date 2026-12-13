using FootballTrivia.Application.Catalog;

namespace FootballTrivia.Application.Games;

public static class PlayerAnswerMatcher
{
    public static bool Matches(string? answer, string? canonicalName, IEnumerable<string>? aliases = null)
    {
        var normalizedAnswer = SearchNameNormalizer.Normalize(answer);
        if (normalizedAnswer.Length is < 2 or > 80) return false;
        return new[] { canonicalName }.Concat(aliases ?? [])
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(SearchNameNormalizer.Normalize)
            .Any(name => name.Length >= 2 && name == normalizedAnswer);
    }
}
