using FootballTrivia.Application.Abstractions;
using FootballTrivia.Application.Games;

namespace FootballTrivia.Infrastructure.Games;

public sealed class GuessPlayerGameMode : IGameMode
{
    public GameMode Mode => GameMode.GuessPlayer;
    public int GetPoints(int revealedClubs = 0) => GuessPlayerScoring.PointsForRevealedClubs(revealedClubs);

    public Task<AnswerValidationResult> CheckAnswerAsync(GameAnswerContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (context.ExpectedPlayerId is not { } playerId || string.IsNullOrWhiteSpace(context.ExpectedPlayerName))
            return Task.FromResult(new AnswerValidationResult(AnswerValidationStatus.PlayerNotFound));
        var valid = PlayerAnswerMatcher.Matches(context.Answer, context.ExpectedPlayerName, context.ExpectedAliases);
        return Task.FromResult(valid
            ? new AnswerValidationResult(AnswerValidationStatus.Valid, playerId, context.ExpectedPlayerName)
            : new AnswerValidationResult(AnswerValidationStatus.PlayerNotFound));
    }
}
