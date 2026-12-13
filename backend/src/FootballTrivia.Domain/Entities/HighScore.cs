namespace FootballTrivia.Domain.Entities;

public sealed class HighScore
{
    public string UserId { get; set; } = string.Empty;
    public string Mode { get; set; } = "Survival";
    public int Score { get; set; }
    public DateTimeOffset AchievedAt { get; set; }
}
