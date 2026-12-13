using FootballTrivia.Application.Abstractions;
using FootballTrivia.Application.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FootballTrivia.Api.Controllers;

[ApiController]
[Route("players")]
public sealed class PlayersController(ICatalogQueryService catalog) : ControllerBase
{
    [HttpGet("search")]
    [ProducesResponseType<IReadOnlyList<PlayerSearchResultDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlayerSearchResultDto>>> Search(
        [FromQuery] string? q,
        CancellationToken cancellationToken = default)
    {
        var query = q?.Trim();
        if (string.IsNullOrWhiteSpace(query) || query.Length is < 2 or > 80)
            return BadRequest("Axtarış 2–80 simvol olmalıdır.");

        return Ok(await catalog.SearchPlayersAsync(query, 8, cancellationToken));
    }
}
