using FootballTrivia.Application.Abstractions;
using FootballTrivia.Application.Games;
using FootballTrivia.Application.Catalog;
using FootballTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FootballTrivia.Infrastructure.Games;

public sealed class GameAnswerValidator(FootballTriviaDbContext db) : IGameAnswerValidator
{
    public async Task<AnswerValidationResult> ValidateTextAnswerAsync(
        int clubAId, int clubBId, string answer, IReadOnlySet<int> usedPlayerIds,
        CancellationToken cancellationToken = default)
    {
        var query = SearchNameNormalizer.Normalize(answer);
        if (query.Length is < 2 or > 80) return new(AnswerValidationStatus.PlayerNotFound);
        var candidates = await db.Players.AsNoTracking()
            .Where(player => player.Clubs.Any(link => link.ClubId == clubAId && link.Club.IsSeniorTeam) &&
                player.Clubs.Any(link => link.ClubId == clubBId && link.Club.IsSeniorTeam))
            .Select(player => new { player.Id, player.Name, player.SearchName, player.SearchAliases })
            .ToListAsync(cancellationToken);
        if (candidates.Count == 0) return new(AnswerValidationStatus.PlayerDidNotPlayForBothClubs);
        var candidateIds = candidates.Select(x => x.Id).ToArray();
        var aliasRows = await db.PlayerAliases.AsNoTracking().Where(alias => candidateIds.Contains(alias.PlayerId))
            .Select(alias => new { alias.PlayerId, alias.Name }).ToListAsync(cancellationToken);
        var aliases = aliasRows.GroupBy(alias => alias.PlayerId).ToDictionary(g => g.Key, g => g.Select(x => x.Name).ToArray());
        var ranked = candidates.Select(candidate => new
        {
            Candidate = candidate,
            Rank = SearchNameNormalizer.Rank(query, candidate.SearchName,
                (aliases.GetValueOrDefault(candidate.Id) ?? []).Concat((candidate.SearchAliases ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries)))
        }).Where(x => x.Rank > 0).OrderByDescending(x => x.Rank).ToArray();
        if (ranked.Length == 0) return new(AnswerValidationStatus.PlayerNotFound);
        if (!query.Contains(' '))
        {
            var exactSurname = ranked.Where(x =>
                SearchNameNormalizer.Normalize(x.Candidate.Name).Split(' ').Contains(query, StringComparer.Ordinal) ||
                (aliases.GetValueOrDefault(x.Candidate.Id) ?? []).Concat((x.Candidate.SearchAliases ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries))
                    .Any(alias => SearchNameNormalizer.Normalize(alias).Split(' ').Contains(query, StringComparer.Ordinal)))
                .ToArray();
            var availableSurname = exactSurname.Where(x => !usedPlayerIds.Contains(x.Candidate.Id)).ToArray();
            if (availableSurname.Length > 1) return new(AnswerValidationStatus.AmbiguousAnswer);
            if (availableSurname.Length == 1)
                return new(AnswerValidationStatus.Valid, availableSurname[0].Candidate.Id, availableSurname[0].Candidate.Name);
            if (exactSurname.Length > 0) return new(AnswerValidationStatus.PlayerAlreadyUsed);
        }
        var topRank = ranked[0].Rank;
        var top = ranked.Where(x => x.Rank == topRank).ToArray();
        var available = top.Where(x => !usedPlayerIds.Contains(x.Candidate.Id)).ToArray();
        if (available.Length == 0) return new(AnswerValidationStatus.PlayerAlreadyUsed);
        if (available.Length > 1)
            return new(AnswerValidationStatus.AmbiguousAnswer);
        return new(AnswerValidationStatus.Valid, available[0].Candidate.Id, available[0].Candidate.Name);
    }

    public async Task<AnswerValidationResult> ValidateAnswerAsync(
        int clubAId,
        int clubBId,
        int playerId,
        IReadOnlySet<int> usedPlayerIds,
        CancellationToken cancellationToken = default)
    {
        if (playerId <= 0)
            return new(AnswerValidationStatus.PlayerNotFound);
        if (clubAId <= 0 || clubBId <= 0)
            return new(AnswerValidationStatus.ClubNotFound);
        if (clubAId == clubBId)
            return new(AnswerValidationStatus.ClubsMustBeDifferent);
        if (usedPlayerIds.Contains(playerId))
            return new(AnswerValidationStatus.PlayerAlreadyUsed);

        var clubCount = await db.Clubs.AsNoTracking()
            .CountAsync(x => x.IsSeniorTeam && (x.Id == clubAId || x.Id == clubBId), cancellationToken);
        if (clubCount != 2)
            return new(AnswerValidationStatus.ClubNotFound);

        var playerName = await db.Players.AsNoTracking()
            .Where(x => x.Id == playerId)
            .Select(x => x.Name)
            .SingleOrDefaultAsync(cancellationToken);
        if (playerName is null)
            return new(AnswerValidationStatus.PlayerNotFound);

        var matchingClubCount = await db.PlayerClubs.AsNoTracking()
            .Where(x => x.PlayerId == playerId && (x.ClubId == clubAId || x.ClubId == clubBId))
            .Select(x => x.ClubId)
            .Distinct()
            .CountAsync(cancellationToken);

        return matchingClubCount == 2
            ? new AnswerValidationResult(AnswerValidationStatus.Valid, playerId, playerName)
            : new AnswerValidationResult(AnswerValidationStatus.PlayerDidNotPlayForBothClubs);
    }
}
