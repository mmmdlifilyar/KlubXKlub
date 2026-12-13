namespace FootballTrivia.Api.Contracts;

public sealed record GameRoomDto(
    string Code,
    string Status,
    int PointsToWin,
    int ClubSelectionSeconds,
    int AnswerSeconds,
    int? RoundNumber,
    int ClubSelectionAttempt,
    DateTimeOffset? DeadlineUtc,
    int? CurrentTurn,
    int? Winner,
    GamePlayerDto Player1,
    GamePlayerDto? Player2,
    string GameMode = "Classic",
    string LeagueMode = "Global",
    string[]? LeagueIds = null,
    IReadOnlyList<FootballTrivia.Application.Catalog.ClubDto>? RandomClubOptions = null,
    string? LeagueName = null,
    IReadOnlyList<FootballTrivia.Application.Catalog.ClubDto>? RevealedClubs = null,
    int RevealSeconds = 10,
    string? RevealedPlayerName = null,
    string? RevealedPlayerPhotoUrl = null,
    string? RevealedPlayerPhotoAttribution = null,
    string? RevealedPlayerPhotoSourceUrl = null);

public sealed record GamePlayerDto(string Name, int? ClubId, int Score, bool Connected, int? LastClubId,
    DateTimeOffset? CooldownUntilUtc = null);
public sealed record TurnChangedDto(int CurrentTurn, string PlayerName, string Reason);
public sealed record AcceptedAnswerDto(int PlayerSlot, int PlayerId, string PlayerName, string SubmittedBy, int Score, int PointsGained = 1);
public sealed record AnswerRejectedDto(string Reason, bool TurnChanged, int? CurrentTurn);
public sealed record GameEndedDto(int? Winner, string WinnerName, string Reason, GameRoomDto Room);
public sealed record GameInviteDto(string RoomCode, string FromUserId, string FromDisplayName);
public sealed record SurvivalStateDto(string Status, int RoundNumber, int Score,
    FootballTrivia.Application.Catalog.ClubDto ClubA, FootballTrivia.Application.Catalog.ClubDto ClubB,
    DateTimeOffset? StartedAtUtc, string? Result = null, string? CorrectPlayerName = null);
public sealed record SurvivalLeaderboardItemDto(int Rank, string DisplayName, int Score, DateTimeOffset AchievedAt);
public sealed record GameResultDto(string Status, int RoundNumber, int TotalRounds, int Score,
    IReadOnlyList<FootballTrivia.Application.Catalog.ClubDto> RevealedClubs, DateTimeOffset? DeadlineUtc,
    DateTimeOffset? CooldownUntilUtc = null, string? Result = null, string? CorrectPlayerName = null,
    string? CorrectPlayerPhotoUrl = null, string? LastRoundPlayerName = null, string? LastRoundPlayerPhotoUrl = null,
    string? CorrectPlayerPhotoAttribution = null, string? CorrectPlayerPhotoSourceUrl = null,
    string? LastRoundPlayerPhotoAttribution = null, string? LastRoundPlayerPhotoSourceUrl = null);
