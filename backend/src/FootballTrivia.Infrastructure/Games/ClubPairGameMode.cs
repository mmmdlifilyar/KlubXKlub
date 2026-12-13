using FootballTrivia.Application.Abstractions;
using FootballTrivia.Application.Games;

namespace FootballTrivia.Infrastructure.Games;

public sealed class ClubPairGameMode(IGameAnswerValidator answerValidator) : IGameMode
{
    public GameMode Mode => GameMode.ClubPair;
    public int GetPoints(int revealedClubs = 0) => 1;

    public Task<AnswerValidationResult> CheckAnswerAsync(GameAnswerContext context, CancellationToken cancellationToken = default)
    {
        if (context.ClubAId is not { } clubA || context.ClubBId is not { } clubB)
            return Task.FromResult(new AnswerValidationResult(AnswerValidationStatus.ClubNotFound));
        return answerValidator.ValidateTextAnswerAsync(clubA, clubB, context.Answer,
            context.UsedPlayerIds ?? new HashSet<int>(), cancellationToken);
    }
}
