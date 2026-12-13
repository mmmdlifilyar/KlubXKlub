namespace FootballTrivia.Application.Catalog;

public sealed record ClubDto(int Id, string Name, string? LogoUrl, string? Country, string? LeagueId = null,
    string? LeagueName = null, string? LogoAttribution = null, string? LogoSourceUrl = null);
