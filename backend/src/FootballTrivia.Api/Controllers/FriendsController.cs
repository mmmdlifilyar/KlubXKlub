using System.Security.Claims;
using FootballTrivia.Application.Abstractions;
using FootballTrivia.Application.Friends;
using FootballTrivia.Api.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FootballTrivia.Api.Controllers;

[ApiController]
[Authorize]
[Route("friends")]
[ServiceFilter(typeof(ApiAntiforgeryFilter))]
public sealed class FriendsController(IFriendshipService friendships) : ControllerBase
{
    [HttpGet]
    public Task<FriendOverviewDto> Get(CancellationToken cancellationToken) =>
        friendships.GetOverviewAsync(CurrentUserId, cancellationToken);

    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<FriendUserDto>>> SearchUsers(
        [FromQuery] string? q, CancellationToken cancellationToken)
    {
        var query = q?.Trim() ?? string.Empty;
        if (query.Length < 2) return BadRequest(new { message = "Axtarış üçün ən azı 2 hərf yazın." });
        return Ok(await friendships.SearchUsersAsync(CurrentUserId, query, cancellationToken));
    }

    [HttpPost("requests")]
    public Task<IActionResult> Send(SendFriendRequest request, CancellationToken cancellationToken) =>
        ExecuteAsync(async () => await friendships.SendRequestAsync(CurrentUserId, request.UserId, cancellationToken),
            StatusCodes.Status201Created);

    [HttpPost("requests/{id:guid}/accept")]
    public Task<IActionResult> Accept(Guid id, CancellationToken cancellationToken) =>
        ExecuteAsync(() => friendships.AcceptAsync(CurrentUserId, id, cancellationToken));

    [HttpPost("requests/{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id, CancellationToken cancellationToken) =>
        ExecuteAsync(() => friendships.RejectAsync(CurrentUserId, id, cancellationToken));

    [HttpDelete("requests/{id:guid}")]
    public Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken) =>
        ExecuteAsync(() => friendships.CancelAsync(CurrentUserId, id, cancellationToken));

    [HttpDelete("{userId}")]
    public Task<IActionResult> Remove(string userId, CancellationToken cancellationToken) =>
        ExecuteAsync(() => friendships.RemoveFriendAsync(CurrentUserId, userId, cancellationToken));

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private async Task<IActionResult> ExecuteAsync(Func<Task> action, int successCode = StatusCodes.Status204NoContent)
    {
        try
        {
            await action();
            return StatusCode(successCode);
        }
        catch (FriendshipException exception)
        {
            var status = exception.Code switch
            {
                "UserNotFound" or "RequestNotFound" or "FriendshipNotFound" => StatusCodes.Status404NotFound,
                "Forbidden" => StatusCodes.Status403Forbidden,
                "RequestExists" => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            var details = new ProblemDetails
            {
                Status = status,
                Title = "Dostluq əməliyyatı tamamlanmadı.",
                Detail = exception.Message
            };
            details.Extensions["code"] = exception.Code;
            return new ObjectResult(details) { StatusCode = status };
        }
    }

    public sealed record SendFriendRequest(string UserId);
}
