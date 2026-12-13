using FootballTrivia.Application.Games;

namespace FootballTrivia.Application.Abstractions;

public interface IGameAnswerValidator
{
    Task<AnswerValidationResult> ValidateAnswerAsync(
        int clubAId,
        int clubBId,
        int playerId,
        IReadOnlySet<int> usedPlayerIds,
        CancellationToken cancellationToken = default);

    Task<AnswerValidationResult> ValidateTextAnswerAsync(
        int clubAId, int clubBId, string answer, IReadOnlySet<int> usedPlayerIds,
        CancellationToken cancellationToken = default);
}
