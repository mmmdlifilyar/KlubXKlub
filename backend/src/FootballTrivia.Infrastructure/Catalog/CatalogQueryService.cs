using FootballTrivia.Application.Abstractions;
using FootballTrivia.Application.Catalog;
using FootballTrivia.Domain.Entities;
using FootballTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FootballTrivia.Infrastructure.Catalog;

public sealed class CatalogQueryService(FootballTriviaDbContext db) : ICatalogQueryService
{
    public async Task<IReadOnlyList<ClubDto>> GetClubsAsync(
        int page, int pageSize, string[]? leagueIds, CancellationToken cancellationToken, bool topClubsOnly = false)
    {
        var offset = (long)(page - 1) * pageSize;
        if (offset > int.MaxValue) return [];

        return await db.Clubs.AsNoTracking()
            .Where(x => x.IsSeniorTeam && (!topClubsOnly || x.IsTopClub) && (leagueIds == null || leagueIds.Length == 0 || leagueIds.Contains(x.LeagueId!)))
            .OrderByDescending(x => x.Players.Select(link => link.PlayerId).Distinct().Count())
            .ThenBy(x => x.Name).ThenBy(x => x.Id)
            .Skip((int)offset).Take(pageSize)
            .Select(x => new ClubDto(x.Id, x.Name, x.LogoSourceUrl == null ? null : x.LogoUrl, x.Country, x.LeagueId, x.League == null ? null : x.League.Name, x.LogoAttribution, x.LogoSourceUrl))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ClubDto>> SearchClubsAsync(
        string query, int limit, string[]? leagueIds, CancellationToken cancellationToken, bool topClubsOnly = false)
    {
        var normalized = SearchNameNormalizer.Normalize(query);
        if (normalized.Length == 0) return [];
        var candidates = await db.Clubs.AsNoTracking()
            .Where(x => x.IsSeniorTeam && (!topClubsOnly || x.IsTopClub) && (leagueIds == null || leagueIds.Length == 0 || leagueIds.Contains(x.LeagueId!)) &&
                (x.SearchName.Contains(normalized) || db.ClubAliases.Any(a => a.ClubId == x.Id && a.NormalizedName.Contains(normalized)) ||
                 EF.Functions.TrigramsAreSimilar(x.SearchName, normalized) || db.ClubAliases.Any(a => a.ClubId == x.Id && EF.Functions.TrigramsAreSimilar(a.NormalizedName, normalized))))
            .OrderByDescending(x => x.Players.Select(link => link.PlayerId).Distinct().Count())
            .Take(300)
            .Select(x => new { x.Id, x.Name, x.SearchName, LogoUrl = x.LogoSourceUrl == null ? null : x.LogoUrl, x.LogoAttribution, x.LogoSourceUrl, x.Country, x.LeagueId, LeagueName = x.League == null ? null : x.League.Name, Popularity = x.Players.Select(link => link.PlayerId).Distinct().Count() })
            .ToListAsync(cancellationToken);
        if (candidates.Count == 0 || normalized.Length == 0) return [];
        var ids = candidates.Select(x => x.Id).ToArray();
        var aliasRows = await db.ClubAliases.AsNoTracking().Where(x => ids.Contains(x.ClubId))
            .Select(x => new { x.ClubId, x.Name }).ToListAsync(cancellationToken);
        var aliases = aliasRows.GroupBy(x => x.ClubId).ToDictionary(x => x.Key, x => x.Select(a => a.Name).ToArray());
        return candidates.Select(x => new { Data = x, Rank = SearchNameNormalizer.Rank(normalized, x.SearchName, aliases.GetValueOrDefault(x.Id)) })
            .Where(x => x.Rank > 0).OrderByDescending(x => x.Rank).ThenByDescending(x => x.Data.Popularity)
            .ThenBy(x => x.Data.Name).Take(Math.Min(8, limit))
            .Select(x => new ClubDto(x.Data.Id, x.Data.Name, x.Data.LogoUrl, x.Data.Country, x.Data.LeagueId, x.Data.LeagueName, x.Data.LogoAttribution, x.Data.LogoSourceUrl)).ToList();
    }

    public async Task<IReadOnlyList<LeagueDto>> GetLeaguesAsync(string? query, CancellationToken cancellationToken)
    {
        var normalized = SearchNameNormalizer.Normalize(query);
        string[] topFiveIds = ["GB1", "ES1", "IT1", "L1", "FR1"];
        return await db.Leagues.AsNoTracking().Where(x => normalized == "" || x.Name.ToLower().Contains(normalized) || x.Id.ToLower().Contains(normalized))
            .OrderBy(x => x.Rank ?? int.MaxValue).ThenBy(x => x.Name)
            .Select(x => new LeagueDto(x.Id, x.Name, x.Country, (x.Rank != null && x.Rank >= 1 && x.Rank <= 5) || topFiveIds.Contains(x.Id),
                x.Clubs.Count(club => club.IsSeniorTeam), x.Rank,
                x.Clubs.Count(club => club.IsSeniorTeam && club.IsTopClub))).Take(500).ToListAsync(cancellationToken);
    }

    public Task<ClubDto?> GetClubAsync(int id, CancellationToken cancellationToken) =>
        db.Clubs.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new ClubDto(x.Id, x.Name, x.LogoSourceUrl == null ? null : x.LogoUrl, x.Country, x.LeagueId, x.League == null ? null : x.League.Name, x.LogoAttribution, x.LogoSourceUrl))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<PlayerSearchResultDto>> SearchPlayersAsync(
        string query, int limit, CancellationToken cancellationToken)
    {
        var normalized = SearchNameNormalizer.Normalize(query);
        if (normalized.Length == 0) return [];
        var candidates = await db.Players.AsNoTracking()
            .Where(x => x.Clubs.Any(link => link.Club.IsSeniorTeam) &&
                (x.SearchName.Contains(normalized) || db.PlayerAliases.Any(a => a.PlayerId == x.Id && a.NormalizedName.Contains(normalized)) ||
                 (x.SearchAliases != null && x.SearchAliases != "" && EF.Functions.ILike(x.SearchAliases, $"%{normalized}%")) ||
                 EF.Functions.TrigramsAreSimilar(x.SearchName, normalized) || db.PlayerAliases.Any(a => a.PlayerId == x.Id && EF.Functions.TrigramsAreSimilar(a.NormalizedName, normalized))))
            .OrderByDescending(x => x.SearchName == normalized)
            .ThenByDescending(x => x.SearchName.StartsWith(normalized))
            .ThenByDescending(x => x.MarketValue ?? 0)
            .Take(500)
            .Select(x => new { x.Id, x.Name, x.SearchName, x.Nationality, PhotoUrl = x.PhotoSourceUrl == null ? null : x.PhotoUrl, x.PhotoAttribution, x.PhotoSourceUrl, x.SearchAliases, Popularity = x.MarketValue ?? 0 })
            .ToListAsync(cancellationToken);
        if (candidates.Count == 0 || normalized.Length == 0) return [];
        var ids = candidates.Select(x => x.Id).ToArray();
        var aliasRows = await db.PlayerAliases.AsNoTracking().Where(x => ids.Contains(x.PlayerId))
            .Select(x => new { x.PlayerId, x.Name }).ToListAsync(cancellationToken);
        var aliases = aliasRows.GroupBy(x => x.PlayerId).ToDictionary(x => x.Key, x => x.Select(a => a.Name).ToArray());
        var clubRows = await db.PlayerClubs.AsNoTracking().Where(x => ids.Contains(x.PlayerId) && x.Club.IsSeniorTeam)
            .Select(x => new { x.PlayerId, ClubName = x.Club.Name }).ToListAsync(cancellationToken);
        var clubNames = clubRows.GroupBy(x => x.PlayerId).ToDictionary(x => x.Key, x => x.Select(a => a.ClubName).Distinct().Take(3).ToArray());
        return candidates.Select(x => new { Data = x, Rank = SearchNameNormalizer.Rank(normalized, x.SearchName,
                (aliases.GetValueOrDefault(x.Id) ?? []).Concat((x.SearchAliases ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries))) })
            .Where(x => x.Rank > 0).OrderByDescending(x => x.Rank).ThenByDescending(x => x.Data.Popularity)
            .ThenBy(x => x.Data.Name).Take(Math.Min(8, limit))
            .Select(x => new PlayerSearchResultDto(x.Data.Id, x.Data.Name, x.Data.Nationality, x.Data.PhotoUrl,
                clubNames.GetValueOrDefault(x.Data.Id), x.Data.PhotoAttribution, x.Data.PhotoSourceUrl)).ToList();
    }

}
