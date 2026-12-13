namespace FootballTrivia.Domain.Entities;

public sealed class GameHistory
{
    public long Id { get; set; }
    public string RoomCode { get; set; } = string.Empty;
    public string Player1UserId { get; set; } = string.Empty;
    public string Player2UserId { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public string Mode { get; set; } = "Classic";
    public string LeagueFilterJson { get; set; } = "[]";
    public int Player1Score { get; set; }
    public int Player2Score { get; set; }
    public int? WinnerSlot { get; set; }
    public string RoundsJson { get; set; } = "[]";
}
