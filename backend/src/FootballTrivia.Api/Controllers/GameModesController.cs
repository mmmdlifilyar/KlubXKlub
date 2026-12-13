using FootballTrivia.Api.Contracts;
using FootballTrivia.Domain.Entities;
using FootballTrivia.Infrastructure.Persistence;
using FootballTrivia.Application.Games;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FootballTrivia.Api.Controllers;

[ApiController]
[Route("games")]
public sealed class GameModesController(FootballTriviaDbContext db) : ControllerBase
{
    [HttpGet("registry")]
    [ProducesResponseType<IReadOnlyList<GameGroupDefinition>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<GameGroupDefinition>> GetRegistry() => Ok(GameRegistry.All);

    [HttpGet("leaderboard")]
    [ProducesResponseType<IReadOnlyList<SurvivalLeaderboardItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SurvivalLeaderboardItemDto>>> GetLeaderboard(CancellationToken cancellationToken)
    {
        var rows = await db.HighScores.AsNoTracking().Where(x => x.Mode == "Survival")
            .Join(db.Users.AsNoTracking(), score => score.UserId, user => user.Id,
                (score, user) => new { user.DisplayName, score.Score, score.AchievedAt })
            .OrderByDescending(x => x.Score).ThenBy(x => x.AchievedAt).Take(20)
            .ToListAsync(cancellationToken);
        return Ok(rows.Select((row, index) => new SurvivalLeaderboardItemDto(
            index + 1, row.DisplayName, row.Score, row.AchievedAt)).ToArray());
    }
}
