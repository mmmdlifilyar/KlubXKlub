namespace FootballTrivia.Application.Catalog;

public sealed record LeagueDto(string Id, string Name, string Country, bool IsTopFive, int SeniorClubCount = 0,
    int? Rank = null, int TopClubCount = 0);
