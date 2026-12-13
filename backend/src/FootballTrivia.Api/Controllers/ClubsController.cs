using FootballTrivia.Application.Abstractions;
using FootballTrivia.Application.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FootballTrivia.Api.Controllers;

[ApiController]
[Route("clubs")]
public sealed class ClubsController(ICatalogQueryService catalog) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ClubDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClubDto>>> Get(
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        [FromQuery] string[]? leagueId = null,
        [FromQuery] bool topClubsOnly = false,
        CancellationToken cancellationToken = default)
    {
        if (q is not null)
        {
            var query = q.Trim();
            if (query.Length is < 2 or > 80) return BadRequest("Axtarış 2–80 simvol olmalıdır.");
            return Ok(await catalog.SearchClubsAsync(query, 8, leagueId, cancellationToken, topClubsOnly));
        }

        if (page < 1 || pageSize is < 1 or > 200)
            return BadRequest("page must be positive and pageSize must be between 1 and 200.");

        return Ok(await catalog.GetClubsAsync(page, pageSize, leagueId, cancellationToken, topClubsOnly));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<ClubDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClubDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var club = await catalog.GetClubAsync(id, cancellationToken);
        return club is null ? NotFound() : Ok(club);
    }
}
