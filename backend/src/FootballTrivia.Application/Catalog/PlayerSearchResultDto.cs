namespace FootballTrivia.Application.Catalog;

public sealed record PlayerSearchResultDto(int Id, string Name, string? Nationality, string? PhotoUrl,
    string[]? ClubNames = null, string? PhotoAttribution = null, string? PhotoSourceUrl = null);
