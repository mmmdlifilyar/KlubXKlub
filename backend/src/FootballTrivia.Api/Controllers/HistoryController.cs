using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using FootballTrivia.Domain.Entities;
using FootballTrivia.Infrastructure.Identity;
using FootballTrivia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FootballTrivia.Api.Controllers;

[ApiController]
[Authorize]
[Route("history")]
public sealed class HistoryController(FootballTriviaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<HistoryPageDto>> Get([FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] string? friendUserId = null, [FromQuery] string? mode = null,
        [FromQuery] string? leagueId = null, CancellationToken ct = default)
    {
        if (page is < 1 or > 100_000 || pageSize is < 1 or > 50 ||
            (mode is not null && mode is not ("Classic" or "Random5" or "Survival" or "GuessPlayer")) ||
            (leagueId is not null && (leagueId.Length > 16 || !Regex.IsMatch(leagueId, "^[A-Za-z0-9_-]+$"))) || friendUserId?.Length > 128)
            return BadRequest("Tarixçə filtrləri etibarsızdır.");
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var all = db.GameHistories.AsNoTracking().Where(x => x.Player1UserId == userId || x.Player2UserId == userId);
        var records = await all.OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        var wins = records.Count(x => GetResult(x, userId) == 1);
        var losses = records.Count(x => GetResult(x, userId) == -1);
        var draws = records.Count(x => GetResult(x, userId) == 0);
        var streak = records.TakeWhile(x => GetResult(x, userId) == (records.Count > 0 ? GetResult(records[0], userId) : 0)).Count();
        var best = 0; var current = 0;
        foreach (var item in records)
        { if (GetResult(item, userId) == 1) { current++; best = Math.Max(best, current); } else current = 0; }
        var peerIds = records.Select(x => x.Player1UserId == userId ? x.Player2UserId : x.Player1UserId).Distinct().ToArray();
        var names = await db.Users.AsNoTracking().Where(x => peerIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
        var heads = records.GroupBy(x => x.Player1UserId == userId ? x.Player2UserId : x.Player1UserId)
            .Select(group => new HeadToHeadDto(group.Key, names.GetValueOrDefault(group.Key, "Oyunçu"),
                group.Count(x => GetResult(x, userId) == 1), group.Count(x => GetResult(x, userId) == -1), group.Count(),
                group.OrderByDescending(x => x.CreatedAt).Take(5).Select(x => GetResult(x, userId)).ToArray()))
            .OrderByDescending(x => x.Games).ToArray();

        var filtered = all.AsQueryable();
        if (!string.IsNullOrWhiteSpace(friendUserId)) filtered = filtered.Where(x => x.Player1UserId == friendUserId || x.Player2UserId == friendUserId);
        if (!string.IsNullOrWhiteSpace(mode)) filtered = filtered.Where(x => x.Mode == mode);
        if (!string.IsNullOrWhiteSpace(leagueId)) filtered = filtered.Where(x => x.LeagueFilterJson.Contains($"\"{leagueId}\""));
        var total = await filtered.CountAsync(ct);
        var items = await filtered.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new { x.Id, x.CreatedAt, x.Mode, x.Player1UserId, x.Player2UserId, x.Player1Score, x.Player2Score, x.WinnerSlot, x.LeagueFilterJson })
            .ToListAsync(ct);
        var ids = items.Select(x => x.Player1UserId == userId ? x.Player2UserId : x.Player1UserId).Distinct().ToArray();
        var itemNames = await db.Users.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
        var mapped = items.Select(x => {
            var selfSlot = x.Player1UserId == userId ? 1 : 2;
            var opponentId = selfSlot == 1 ? x.Player2UserId : x.Player1UserId;
            var myScore = selfSlot == 1 ? x.Player1Score : x.Player2Score;
            var opponentScore = selfSlot == 1 ? x.Player2Score : x.Player1Score;
            // Older records may have a winner but no persisted score; keep the result row consistent.
            if (myScore == 0 && opponentScore == 0 && x.WinnerSlot is not null)
            {
                if (x.WinnerSlot == selfSlot) myScore = 1;
                else opponentScore = 1;
            }
            return new MatchSummaryDto(x.Id, x.CreatedAt, x.Mode, itemNames.GetValueOrDefault(opponentId, "Oyunçu"),
                myScore, opponentScore,
                x.WinnerSlot == null ? 0 : x.WinnerSlot == selfSlot ? 1 : -1, x.LeagueFilterJson);
        }).ToArray();
        return Ok(new HistoryPageDto(new HistoryStatsDto(records.Count, wins, losses, draws,
            records.Count == 0 ? 0 : Math.Round(wins * 100d / records.Count), streak, best), heads, mapped, total, page, pageSize));
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<MatchDetailDto>> Detail(long id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var game = await db.GameHistories.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id &&
            (x.Player1UserId == userId || x.Player2UserId == userId), ct);
        if (game is null) return NotFound();
        var p1 = await db.Users.Where(x => x.Id == game.Player1UserId).Select(x => x.DisplayName).SingleOrDefaultAsync(ct) ?? "Oyunçu";
        var p2 = await db.Users.Where(x => x.Id == game.Player2UserId).Select(x => x.DisplayName).SingleOrDefaultAsync(ct) ?? "Oyunçu";
        var storedRounds = JsonSerializer.Deserialize<StoredRound[]>(game.RoundsJson, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
        var clubIds = storedRounds.SelectMany(x => new int?[] { x.Club1Id, x.Club2Id }).Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        var clubs = await db.Clubs.AsNoTracking().Where(x => clubIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var rounds = storedRounds.Select(x => new MatchRoundDto(x.RoundNumber,
            x.Club1Id is { } a ? clubs.GetValueOrDefault(a) : null, x.Club2Id is { } b ? clubs.GetValueOrDefault(b) : null,
            x.CorrectPlayerName, x.AnsweredBy, x.AnsweredAtUtc, x.TimeTakenSeconds)).ToArray();
        var player1Score = game.Player1Score;
        var player2Score = game.Player2Score;
        if (player1Score == 0 && player2Score == 0 && game.WinnerSlot is 1 or 2)
        {
            if (game.WinnerSlot == 1) player1Score = 1;
            else player2Score = 1;
        }
        return Ok(new MatchDetailDto(game.Id, game.CreatedAt, p1, p2, game.Mode, game.LeagueFilterJson,
            player1Score, player2Score, game.WinnerSlot, rounds));
    }

    private static int GetResult(GameHistory x, string userId)
    {
        if (x.WinnerSlot is null) return 0;
        var mySlot = x.Player1UserId == userId ? 1 : 2;
        return x.WinnerSlot == mySlot ? 1 : -1;
    }

    public sealed record HistoryStatsDto(int TotalGames, int Wins, int Losses, int Draws, double WinRate, int CurrentStreak, int BestStreak);
    public sealed record HeadToHeadDto(string FriendUserId, string FriendName, int Wins, int Losses, int Games, int[] LastFiveResults);
    public sealed record MatchSummaryDto(long Id, DateTimeOffset CreatedAt, string Mode, string OpponentName, int MyScore, int OpponentScore, int Result, string LeagueFilterJson);
    public sealed record HistoryPageDto(HistoryStatsDto Stats, HeadToHeadDto[] HeadToHead, MatchSummaryDto[] Items, int TotalCount, int Page, int PageSize);
    public sealed record MatchDetailDto(long Id, DateTimeOffset CreatedAt, string Player1Name, string Player2Name,
        string Mode, string LeagueFilterJson, int Player1Score, int Player2Score, int? WinnerSlot, MatchRoundDto[] Rounds);
    public sealed record MatchRoundDto(int RoundNumber, string? Club1Name, string? Club2Name,
        string? CorrectPlayerName, string? AnsweredBy, DateTimeOffset? AnsweredAtUtc, int TimeTakenSeconds);
    private sealed record StoredRound(int RoundNumber, int? Club1Id, int? Club2Id,
        string? CorrectPlayerName, string? AnsweredBy, DateTimeOffset? AnsweredAtUtc, int TimeTakenSeconds);
}
