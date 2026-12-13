using FootballTrivia.Application.Catalog;

namespace FootballTrivia.Application.Abstractions;

public interface ICatalogQueryService
{
    Task<IReadOnlyList<ClubDto>> GetClubsAsync(int page, int pageSize, string[]? leagueIds, CancellationToken cancellationToken, bool topClubsOnly = false);
    Task<IReadOnlyList<ClubDto>> SearchClubsAsync(string query, int limit, string[]? leagueIds, CancellationToken cancellationToken, bool topClubsOnly = false);
    Task<IReadOnlyList<LeagueDto>> GetLeaguesAsync(string? query, CancellationToken cancellationToken);
    Task<ClubDto?> GetClubAsync(int id, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlayerSearchResultDto>> SearchPlayersAsync(string query, int limit, CancellationToken cancellationToken);
}
