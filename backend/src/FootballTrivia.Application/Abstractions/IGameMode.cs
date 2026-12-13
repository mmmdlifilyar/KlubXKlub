using FootballTrivia.Application.Games;

namespace FootballTrivia.Application.Abstractions;

public interface IGameMode
{
    GameMode Mode { get; }
    int GetPoints(int revealedClubs = 0);
    Task<AnswerValidationResult> CheckAnswerAsync(GameAnswerContext context, CancellationToken cancellationToken = default);
}
