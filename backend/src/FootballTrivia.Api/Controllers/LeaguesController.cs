using FootballTrivia.Application.Abstractions;
using FootballTrivia.Application.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FootballTrivia.Api.Controllers;

[ApiController]
[Route("leagues")]
public sealed class LeaguesController(ICatalogQueryService catalog) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<LeagueDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<LeagueDto>> Get([FromQuery] string? q, CancellationToken cancellationToken) =>
        catalog.GetLeaguesAsync(q, cancellationToken);
}
