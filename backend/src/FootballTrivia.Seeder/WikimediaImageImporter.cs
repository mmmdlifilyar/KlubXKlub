using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using FootballTrivia.Application.Catalog;
using FootballTrivia.Domain.Entities;
using FootballTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FootballTrivia.Seeder;

public static class WikimediaImageImporter
{
    private const string Api = "https://commons.wikimedia.org/w/api.php";
    private static readonly HashSet<string> AllowedLicenses = new(StringComparer.OrdinalIgnoreCase)
    {
        "CC0", "CC BY 4.0", "CC BY-SA 4.0", "CC BY 3.0", "CC BY-SA 3.0",
        "CC BY 2.0", "CC BY-SA 2.0", "Public domain", "PD-US", "PD-old"
    };

    public static async Task ImportAsync(FootballTriviaDbContext db, string imageRoot, int limit, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Path.Combine(imageRoot, "players"));
        Directory.CreateDirectory(Path.Combine(imageRoot, "clubs"));
        var attributionFile = Path.Combine(imageRoot, "attributions.jsonl");
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ClubXClub/1.0 (Wikimedia Commons licensed artwork importer)");
        var savedPlayers = 0;
        var savedClubs = 0;

        var playerIds = await db.Players.AsNoTracking()
            .Where(x => x.Clubs.Any(link => link.Club.IsSeniorTeam) &&
                (x.PhotoUrl == null || !x.PhotoUrl.StartsWith("/images/players/")))
            .OrderByDescending(x => x.MarketValue ?? 0).ThenBy(x => x.Id).Take(limit)
            .Select(x => x.Id).ToListAsync(ct);
        foreach (var id in playerIds)
        {
            var player = await db.Players.SingleAsync(x => x.Id == id, ct);
            var asset = await FindAndDownloadAsync(client, player.Name, "footballer", imageRoot, "players", id, ct);
            if (asset is null) continue;
            player.PhotoUrl = asset.LocalUrl;
            player.PhotoAttribution = BuildAttribution(asset);
            player.PhotoSourceUrl = asset.SourcePage;
            await SaveAttributionAsync(attributionFile, "player", id, player.Name, asset, ct);
            await db.SaveChangesAsync(ct);
            savedPlayers++;
            await Task.Delay(TimeSpan.FromMilliseconds(1100), ct);
        }

        var clubIds = await db.Clubs.AsNoTracking()
            .Where(x => x.IsSeniorTeam && (x.LogoUrl == null || !x.LogoUrl.StartsWith("/images/clubs/")))
            .OrderByDescending(x => x.IsTopClub).ThenByDescending(x => x.Players.Select(link => link.PlayerId).Distinct().Count())
            .ThenBy(x => x.Id).Take(limit).Select(x => x.Id).ToListAsync(ct);
        foreach (var id in clubIds)
        {
            var club = await db.Clubs.SingleAsync(x => x.Id == id, ct);
            var asset = await FindAndDownloadAsync(client, club.Name, "football club logo crest", imageRoot, "clubs", id, ct);
            if (asset is null) continue;
            club.LogoUrl = asset.LocalUrl;
            club.LogoAttribution = BuildAttribution(asset);
            club.LogoSourceUrl = asset.SourcePage;
            await SaveAttributionAsync(attributionFile, "club", id, club.Name, asset, ct);
            await db.SaveChangesAsync(ct);
            savedClubs++;
            await Task.Delay(TimeSpan.FromMilliseconds(1100), ct);
        }

        var missingPlayers = await db.Players.CountAsync(x => x.Clubs.Any(link => link.Club.IsSeniorTeam) &&
            (x.PhotoUrl == null || !x.PhotoUrl.StartsWith("/images/players/")), ct);
        var missingClubs = await db.Clubs.CountAsync(x => x.IsSeniorTeam &&
            (x.LogoUrl == null || !x.LogoUrl.StartsWith("/images/clubs/")), ct);
        Console.WriteLine($"Wikimedia Commons import: players saved={savedPlayers}; senior clubs saved={savedClubs}; remaining players={missingPlayers}; remaining senior clubs={missingClubs}.");
        Console.WriteLine($"Per-file license and attribution records: {attributionFile}");
    }

    private static async Task<DownloadedAsset?> FindAndDownloadAsync(HttpClient client, string name, string kind,
        string imageRoot, string category, int id, CancellationToken ct)
    {
        var search = $"filetype:bitmap \"{name}\" {kind}";
        var uri = $"{Api}?action=query&generator=search&gsrnamespace=6&gsrlimit=5&gsrsearch={Uri.EscapeDataString(search)}&prop=imageinfo&iiprop=url%7Cextmetadata&iiurlwidth=512&format=json";
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                using var response = await client.GetAsync(uri, ct);
                if (response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2 + attempt * 3), ct);
                    continue;
                }
                response.EnsureSuccessStatusCode();
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                if (!doc.RootElement.TryGetProperty("query", out var query) || !query.TryGetProperty("pages", out var pages)) return null;
                foreach (var page in pages.EnumerateObject())
                {
                    var title = page.Value.GetProperty("title").GetString() ?? "";
                    if (!TitleLooksRelevant(title, name, category == "clubs")) continue;
                    var image = page.Value.GetProperty("imageinfo")[0];
                    var meta = image.GetProperty("extmetadata");
                    var license = Meta(meta, "LicenseShortName");
                    if (!AllowedLicenses.Contains(license)) continue;
                    var thumb = image.TryGetProperty("thumburl", out var thumbUrl) ? thumbUrl.GetString() : null;
                    var source = image.TryGetProperty("descriptionurl", out var sourceUrl) ? sourceUrl.GetString() : null;
                    if (string.IsNullOrWhiteSpace(thumb) || string.IsNullOrWhiteSpace(source)) continue;
                    using var imageResponse = await client.GetAsync(thumb, ct);
                    if (!imageResponse.IsSuccessStatusCode) continue;
                    var mediaType = imageResponse.Content.Headers.ContentType?.MediaType;
                    var extension = mediaType switch { "image/jpeg" => ".jpg", "image/png" => ".png", "image/webp" => ".webp", _ => null };
                    if (extension is null || imageResponse.Content.Headers.ContentLength > 4_000_000) continue;
                    var bytes = await imageResponse.Content.ReadAsByteArrayAsync(ct);
                    if (bytes.Length == 0 || bytes.Length > 4_000_000) continue;
                    var relative = Path.Combine(category, $"{id}{extension}");
                    var path = Path.Combine(imageRoot, relative);
                    await File.WriteAllBytesAsync(path, bytes, ct);
                    return new DownloadedAsset("/images/" + relative.Replace('\\', '/'), thumb, source,
                        license, Meta(meta, "Artist"), Meta(meta, "Attribution"), Meta(meta, "LicenseUrl"));
                }
                return null;
            }
            catch (HttpRequestException) when (attempt < 2) { await Task.Delay(TimeSpan.FromSeconds(2 + attempt * 3), ct); }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested && attempt < 2) { await Task.Delay(TimeSpan.FromSeconds(2 + attempt * 3), ct); }
        }
        return null;
    }

    private static bool TitleLooksRelevant(string title, string entityName, bool club)
    {
        static string Normalize(string value) => SearchNameNormalizer.Normalize(value.Replace("File:", "", StringComparison.OrdinalIgnoreCase));
        var tokens = Normalize(entityName).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(x => x.Length > 2).ToArray();
        if (tokens.Length == 0) return false;
        var normalizedTitle = Normalize(title);
        var matches = tokens.Count(normalizedTitle.Contains);
        return matches >= Math.Max(1, (int)Math.Ceiling(tokens.Length * (club ? .7 : .8)));
    }

    private static string Meta(JsonElement metadata, string key) => metadata.TryGetProperty(key, out var item)
        ? Regex.Replace(item.TryGetProperty("value", out var value) ? value.GetString() ?? "" : "", "<[^>]+>", " ").Trim()
        : "";

    private static async Task SaveAttributionAsync(string file, string entityType, int id, string name,
        DownloadedAsset asset, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(new
        {
            entityType, id, name, localUrl = asset.LocalUrl, sourceImageUrl = asset.SourceImageUrl,
            sourcePage = asset.SourcePage, license = asset.License, licenseUrl = asset.LicenseUrl,
            creator = asset.Creator, attribution = asset.Attribution, importedAtUtc = DateTimeOffset.UtcNow
        });
        await File.AppendAllTextAsync(file, json + Environment.NewLine, ct);
    }

    private static string BuildAttribution(DownloadedAsset asset)
    {
        var parts = new[] { asset.Creator, asset.Attribution, asset.License }
            .Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var attribution = string.Join(" · ", parts);
        return attribution.Length <= 500 ? attribution : attribution[..500];
    }

    private sealed record DownloadedAsset(string LocalUrl, string SourceImageUrl, string SourcePage,
        string License, string Creator, string Attribution, string LicenseUrl);
}
