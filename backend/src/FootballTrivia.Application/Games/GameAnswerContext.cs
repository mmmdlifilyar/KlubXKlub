namespace FootballTrivia.Application.Games;

public sealed record GameAnswerContext(
    string Answer,
    int? ClubAId = null,
    int? ClubBId = null,
    int? ExpectedPlayerId = null,
    string? ExpectedPlayerName = null,
    IReadOnlyList<string>? ExpectedAliases = null,
    IReadOnlySet<int>? UsedPlayerIds = null);
