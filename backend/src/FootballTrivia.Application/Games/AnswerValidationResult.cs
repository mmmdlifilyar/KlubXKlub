namespace FootballTrivia.Application.Games;

public sealed record AnswerValidationResult(
    AnswerValidationStatus Status,
    int? PlayerId = null,
    string? PlayerName = null)
{
    public bool IsValid => Status == AnswerValidationStatus.Valid;
}
