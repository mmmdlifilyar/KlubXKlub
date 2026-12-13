using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FootballTrivia.Application.Catalog;

public static partial class SearchNameNormalizer
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var expanded = value.Replace("ø", "o", StringComparison.OrdinalIgnoreCase)
            .Replace("đ", "d", StringComparison.OrdinalIgnoreCase)
            .Replace("ł", "l", StringComparison.OrdinalIgnoreCase)
            .Replace("ß", "ss", StringComparison.OrdinalIgnoreCase)
            .Replace("æ", "ae", StringComparison.OrdinalIgnoreCase)
            .Replace("œ", "oe", StringComparison.OrdinalIgnoreCase)
            .Replace("ı", "i", StringComparison.OrdinalIgnoreCase)
            .Replace("İ", "i", StringComparison.OrdinalIgnoreCase)
            .Replace("ð", "d", StringComparison.OrdinalIgnoreCase)
            .Replace("þ", "th", StringComparison.OrdinalIgnoreCase);
        var decomposed = expanded.Normalize(NormalizationForm.FormD);
        var output = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                output.Append(ch);
        var lower = output.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
        return Separators().Replace(lower, " ").Replace('/', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Aggregate(new StringBuilder(), (builder, token) => builder.Length == 0
                ? builder.Append(token)
                : builder.Append(' ').Append(token)).ToString().Trim();
    }

    public static int Rank(string query, string candidate, IEnumerable<string>? aliases = null)
    {
        var q = Normalize(query);
        if (q.Length == 0) return 0;
        var all = new[] { candidate }.Concat(aliases ?? []);
        var best = 0;
        foreach (var raw in all)
        {
            var name = Normalize(raw);
            if (name.Length == 0) continue;
            var score = name == q ? 600 : name.StartsWith(q, StringComparison.Ordinal) ? 500 :
                TokenPrefixMatch(q, name) ? 400 : name.Contains(q, StringComparison.Ordinal) ? 300 :
                q.Length >= 5 && EditDistanceWithin(q, name, q.Length < 9 ? 1 : 2) ? 100 : 0;
            best = Math.Max(best, score);
        }
        return best;
    }

    private static bool TokenPrefixMatch(string query, string name)
    {
        var queryTokens = query.Split(' ').Where(x => !StopWords.Contains(x)).ToArray();
        var nameTokens = name.Split(' ').Where(x => !StopWords.Contains(x)).ToArray();
        return queryTokens.Length > 0 && queryTokens.All(q => nameTokens.Any(n => n.StartsWith(q, StringComparison.Ordinal)));
    }

    private static bool EditDistanceWithin(string query, string candidate, int maxDistance)
    {
        var candidateTokens = candidate.Split(' ');
        var queryTokens = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (queryTokens.Length > 1)
            return queryTokens.All(q => candidateTokens.Any(token => EditDistanceWithin(q, token, q.Length < 9 ? 1 : 2)));
        foreach (var token in candidateTokens)
        {
            if (Math.Abs(token.Length - query.Length) > maxDistance) continue;
            var previous = Enumerable.Range(0, token.Length + 1).ToArray();
            for (var i = 1; i <= query.Length; i++)
            {
                var current = new int[token.Length + 1]; current[0] = i;
                var rowMin = i;
                for (var j = 1; j <= token.Length; j++)
                {
                    current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (query[i - 1] == token[j - 1] ? 0 : 1));
                    rowMin = Math.Min(rowMin, current[j]);
                }
                if (rowMin > maxDistance) break;
                previous = current;
            }
            if (previous[token.Length] <= maxDistance) return true;
        }
        return false;
    }

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
        { "de", "fc", "cf", "club", "the", "of", "sc", "ac", "as", "afc" };

    [GeneratedRegex("[-'’.`´]", RegexOptions.CultureInvariant)]
    private static partial Regex Separators();
}
