namespace FootballTrivia.Domain.Entities;

public sealed class GameResult
{
    public long Id { get; set; }
    public string? UserId { get; set; }
    public string Mode { get; set; } = string.Empty;
    public int Score { get; set; }
    public int RoundsPlayed { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
