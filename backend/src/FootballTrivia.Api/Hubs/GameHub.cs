using System.Security.Cryptography;
using System.Text.Json;
using FootballTrivia.Api.Contracts;
using FootballTrivia.Application.Abstractions;
using FootballTrivia.Application.Catalog;
using FootballTrivia.Application.Games;
using FootballTrivia.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FootballTrivia.Api.Hubs;

public sealed class GameHub(
    IEnumerable<IGameMode> gameModes,
    IGameStateStore stateStore,
    FootballTriviaDbContext db,
    IHubContext<GameHub> hubContext,
    ILogger<GameHub> logger) : Hub
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private readonly IReadOnlyDictionary<GameMode, IGameMode> _gameModes = gameModes.ToDictionary(x => x.Mode);

    public async Task<string> CreateRoom(
        string displayName,
        int pointsToWin = 3,
        int clubSelectionSeconds = 60,
        int answerSeconds = 20,
        string gameMode = "Classic",
        string leagueMode = "Global",
        string? leagueId = null,
        int revealSeconds = 10)
    {
        var name = ValidateName(displayName);
        try { GameRegistry.EnsureAllowed(gameMode is "ClubPair" ? "Classic" : gameMode, multiplayer: true); }
        catch (ArgumentException) { throw new HubException("Bu oyun rejimi otaq formatında mövcud deyil."); }
        if (pointsToWin is not (3 or 5))
            throw new HubException("pointsToWin must be 3 or 5.");
        if (clubSelectionSeconds is < 15 or > 180)
            throw new HubException("clubSelectionSeconds must be between 15 and 180.");
        if (answerSeconds < 5 || answerSeconds > (gameMode == "GuessPlayer" ? 300 : 120))
            throw new HubException("answerSeconds must be between 5 and 120.");
        if (revealSeconds is < 5 or > 60)
            throw new HubException("revealSeconds must be between 5 and 60.");
        if (gameMode == "ClubPair") gameMode = "Classic";
        var allowedLeagueIds = await ResolveLeagueFilterAsync(leagueMode, leagueId, Context.ConnectionAborted);
        var leagueName = leagueMode switch
        {
            "TopFive" => "Top 5 liqa",
            "TopClubs" => "Top klublar",
            "Custom" => await db.Leagues.AsNoTracking().Where(x => x.Id == allowedLeagueIds[0]).Select(x => x.Name).SingleAsync(Context.ConnectionAborted),
            _ => "Global"
        };
        if (gameMode == "Random5" && await EligibleClubCountAsync(allowedLeagueIds, leagueMode, Context.ConnectionAborted) < 5)
            throw new HubException("Bu liqada təsadüfi 5 klub rejimi üçün kifayət qədər əsas komanda yoxdur.");

        GameRoom room;
        string code;
        do
        {
            code = CreateCode();
            room = new GameRoom(code, pointsToWin, clubSelectionSeconds, answerSeconds,
                new GamePlayer(name, Context.ConnectionId, Context.UserIdentifier), gameMode, leagueMode, allowedLeagueIds, leagueName, revealSeconds);
            if (gameMode == "Random5") room.RandomClubOptions = await SelectRandomFiveAsync(room, Context.ConnectionAborted);
        } while (!stateStore.TryAdd($"room:{code}", room));

        await Groups.AddToGroupAsync(Context.ConnectionId, code);
        await Clients.Group(code).SendAsync("RoomUpdated", ToDto(room));
        return code;
    }

    public async Task<GameRoomDto> JoinRoom(string roomCode, string displayName)
    {
        var name = ValidateName(displayName);
        if (string.IsNullOrWhiteSpace(roomCode) || roomCode.Trim().Length != 6 ||
            roomCode.Trim().ToUpperInvariant().Any(character => !Alphabet.Contains(character)))
            throw new HubException("Otaq kodu düzgün deyil. Altı simvollu kodu yoxlayın.");
        var room = FindRoom(roomCode);
        await room.Gate.WaitAsync(Context.ConnectionAborted);
        try
        {
            if (room.Status != RoomStatus.Waiting || room.Player2 is not null)
                throw new HubException("Room is full or the game has already started.");

            room.Player2 = new GamePlayer(name, Context.ConnectionId);
            room.Player2.UserId = Context.UserIdentifier;
            await Groups.AddToGroupAsync(Context.ConnectionId, room.Code);
            if (room.GameMode == "GuessPlayer")
                await StartGuessPlayerRoundAsync(room, incrementRound: false, Context.ConnectionAborted);
            else
            {
                room.DeadlineUtc = DateTimeOffset.UtcNow.AddSeconds(room.ClubSelectionSeconds);
                ArmClock(room);
            }
            var snapshot = ToDto(room);
            await Clients.Group(room.Code).SendAsync("RoomUpdated", snapshot);
            if (room.GameMode == "GuessPlayer")
            {
                await Clients.Group(room.Code).SendAsync("GameStarted", snapshot);
            }
            return snapshot;
        }
        finally { room.Gate.Release(); }
    }

    public async Task InviteFriend(string friendUserId, string roomCode)
    {
        var userId = Context.UserIdentifier;
        if (string.IsNullOrWhiteSpace(userId))
            throw new HubException("Dostuna oyun dəvəti göndərmək üçün hesaba daxil olmalısan.");
        if (string.IsNullOrWhiteSpace(friendUserId) || friendUserId == userId)
            throw new HubException("Dost seçimi etibarsızdır.");

        var areFriends = await db.Friendships.AsNoTracking().AnyAsync(friendship =>
            friendship.Status == FootballTrivia.Domain.Entities.FriendshipStatus.Accepted &&
            ((friendship.UserLowId == userId && friendship.UserHighId == friendUserId) ||
             (friendship.UserHighId == userId && friendship.UserLowId == friendUserId)),
            Context.ConnectionAborted);
        if (!areFriends) throw new HubException("Oyun dəvəti yalnız dostlara göndərilə bilər.");

        var room = FindRoom(roomCode);
        await room.Gate.WaitAsync(Context.ConnectionAborted);
        try
        {
            if (room.Player1.ConnectionId != Context.ConnectionId || room.Player2 is not null ||
                room.Status != RoomStatus.Waiting)
                throw new HubException("Bu otaq dost dəvəti üçün hazır deyil.");

            var displayName = await db.Users.AsNoTracking()
                .Where(user => user.Id == userId)
                .Select(user => user.DisplayName)
                .SingleOrDefaultAsync(Context.ConnectionAborted) ?? room.Player1.Name;

            await Clients.User(friendUserId).SendAsync("GameInviteReceived",
                new GameInviteDto(room.Code, userId, displayName), Context.ConnectionAborted);
        }
        finally { room.Gate.Release(); }
    }

    public async Task<SurvivalStateDto> StartSurvival(string displayName, string leagueMode = "Global", string? leagueId = null)
    {
        try { GameRegistry.EnsureAllowed("Survival", multiplayer: false); }
        catch (ArgumentException) { throw new HubException("Sağ qalma rejimi yalnız tək oyunçu üçündür."); }
        var name = ValidateName(displayName);
        var allowedLeagues = await ResolveLeagueFilterAsync(leagueMode, leagueId, Context.ConnectionAborted);
        stateStore.Remove<SurvivalSession>($"survival:{Context.ConnectionId}", out var previous);
        previous?.Clock.Cancel();
        var session = new SurvivalSession(Context.ConnectionId, Context.UserIdentifier, name, allowedLeagues, leagueMode);
        stateStore.TryAdd($"survival:{Context.ConnectionId}", session);
        await session.Gate.WaitAsync(Context.ConnectionAborted);
        try
        {
            if (!await StartSurvivalRoundAsync(session, Context.ConnectionAborted))
                throw new HubException("Seçilmiş liqada ortaq futbolçulu klub cütü tapılmadı.");
            var snapshot = ToDto(session);
            await Clients.Caller.SendAsync("SurvivalUpdated", snapshot);
            return snapshot;
        }
        finally { session.Gate.Release(); }
    }

    public async Task<SurvivalStateDto?> GetSurvivalState()
    {
        var session = stateStore.Get<SurvivalSession>($"survival:{Context.ConnectionId}");
        if (session is null) return null;
        await session.Gate.WaitAsync(Context.ConnectionAborted);
        try { return ToDto(session); }
        finally { session.Gate.Release(); }
    }

    public async Task SubmitSurvivalAnswer(string answer, int roundNumber)
    {
        var session = stateStore.Get<SurvivalSession>($"survival:{Context.ConnectionId}")
            ?? throw new HubException("Sağ qalma oyunu aktiv deyil.");
        await session.Gate.WaitAsync(Context.ConnectionAborted);
        try
        {
            if (session.Status != "Playing" || roundNumber != session.RoundNumber) return;
            var checkedAnswer = await _gameModes[GameMode.Survival].CheckAnswerAsync(new GameAnswerContext(
                answer, session.ClubA!.Id, session.ClubB!.Id, UsedPlayerIds: session.UsedPlayerIds), Context.ConnectionAborted);
            if (!checkedAnswer.IsValid)
            {
                session.Status = "Ended";
                session.Result = "WrongAnswer";
                session.CorrectPlayerName = await FindAnyUnusedAnswerAsync(session.ClubA.Id, session.ClubB.Id, session.UsedPlayerIds, Context.ConnectionAborted);
                session.Clock.Cancel();
                await SaveSurvivalResultAsync(session);
                await Clients.Caller.SendAsync("SurvivalUpdated", ToDto(session));
                return;
            }

            session.Score += _gameModes[GameMode.Survival].GetPoints();
            session.UsedPlayerIds.Add(checkedAnswer.PlayerId!.Value);
            session.RoundNumber++;
            session.Result = null;
            if (!await StartSurvivalRoundAsync(session, Context.ConnectionAborted))
            {
                session.Status = "Ended";
                session.Result = "NoPairsRemaining";
                await SaveSurvivalResultAsync(session);
            }
            await Clients.Caller.SendAsync("SurvivalUpdated", ToDto(session));
        }
        finally { session.Gate.Release(); }
    }

    public async Task<GameResultDto> StartGuessPlayerSolo(string displayName, int revealSeconds = 10, int answerSeconds = 120,
        string leagueMode = "Global", string? leagueId = null)
    {
        try { GameRegistry.EnsureAllowed("GuessPlayerSolo", multiplayer: false); }
        catch (ArgumentException) { throw new HubException("Bu rejim tək oyunçu formatında mövcud deyil."); }
        var name = ValidateName(displayName);
        if (revealSeconds is < 5 or > 60) throw new HubException("Klubun açılma intervalı 5–60 saniyə aralığında olmalıdır.");
        if (answerSeconds is < 30 or > 300) throw new HubException("Raund müddəti 30–300 saniyə aralığında olmalıdır.");
        var allowedLeagues = await ResolveLeagueFilterAsync(leagueMode, leagueId, Context.ConnectionAborted);
        stateStore.Remove<SoloGuessSession>($"guess-solo:{Context.ConnectionId}", out var previous);
        previous?.Clock.Cancel();
        var session = new SoloGuessSession(Context.ConnectionId, Context.UserIdentifier, name, allowedLeagues,
            revealSeconds, answerSeconds, leagueMode);
        stateStore.TryAdd($"guess-solo:{Context.ConnectionId}", session);
        await session.Gate.WaitAsync(Context.ConnectionAborted);
        try
        {
            if (!await StartSoloGuessRoundAsync(session, Context.ConnectionAborted))
                throw new HubException("Seçilmiş liqada kifayət qədər klub karyerası olan futbolçu tapılmadı.");
            var snapshot = ToDto(session);
            await Clients.Caller.SendAsync("GuessPlayerUpdated", snapshot);
            RunSoloGuessClock(session);
            return snapshot;
        }
        finally { session.Gate.Release(); }
    }

    public async Task<GameResultDto?> GetGuessPlayerSoloState()
    {
        var session = stateStore.Get<SoloGuessSession>($"guess-solo:{Context.ConnectionId}");
        if (session is null) return null;
        await session.Gate.WaitAsync(Context.ConnectionAborted);
        try { return ToDto(session); }
        finally { session.Gate.Release(); }
    }

    public async Task SubmitGuessPlayerSoloAnswer(string answer, int roundNumber)
    {
        var session = stateStore.Get<SoloGuessSession>($"guess-solo:{Context.ConnectionId}")
            ?? throw new HubException("Futbolçunu tap oyunu aktiv deyil.");
        await session.Gate.WaitAsync(Context.ConnectionAborted);
        try
        {
            if (session.Status != "Playing" || roundNumber != session.RoundNumber) return;
            var now = DateTimeOffset.UtcNow;
            if (session.CooldownUntilUtc > now) throw new HubException("Növbəti cavab üçün bir az gözlə.");
            var result = await _gameModes[GameMode.GuessPlayer].CheckAnswerAsync(new GameAnswerContext(answer,
                ExpectedPlayerId: session.PlayerId, ExpectedPlayerName: session.PlayerName, ExpectedAliases: session.Aliases), Context.ConnectionAborted);
            if (!result.IsValid)
            {
                session.CooldownUntilUtc = now.AddSeconds(1);
                await Clients.Caller.SendAsync("GuessAnswerRejected", new { session.RoundNumber, session.CooldownUntilUtc });
                await Clients.Caller.SendAsync("GuessPlayerUpdated", ToDto(session));
                return;
            }

            session.Score += _gameModes[GameMode.GuessPlayer].GetPoints(session.RevealedCount);
            var pointsEarned = _gameModes[GameMode.GuessPlayer].GetPoints(session.RevealedCount);
            session.LastRoundPlayerName = result.PlayerName;
                        session.LastRoundPlayerPhotoUrl = session.PlayerPhotoUrl;
                        session.LastRoundPlayerPhotoAttribution = session.PlayerPhotoAttribution;
                        session.LastRoundPlayerPhotoSourceUrl = session.PlayerPhotoSourceUrl;
            await Clients.Caller.SendAsync("GuessSoloRoundWon", new { PlayerName = result.PlayerName, PlayerPhotoUrl = session.PlayerPhotoUrl, PointsGained = pointsEarned, TotalScore = session.Score });
            session.RoundNumber++;
            session.CooldownUntilUtc = null;
            if (session.RoundNumber > session.TotalRounds)
            {
                session.Status = "Ended";
                session.Result = "Completed";
                session.CorrectPlayerName = result.PlayerName;
                session.Clock.Cancel();
                await SaveGameResultAsync(session.UserId, "GuessPlayer", session.Score, session.TotalRounds);
            }
            else if (!await StartSoloGuessRoundAsync(session, Context.ConnectionAborted))
            {
                session.Status = "Ended";
                session.Result = "NoPlayersRemaining";
                session.Clock.Cancel();
                await SaveGameResultAsync(session.UserId, "GuessPlayer", session.Score, session.RoundNumber - 1);
            }
            await Clients.Caller.SendAsync("GuessPlayerUpdated", ToDto(session));
            if (session.Status == "Playing") RunSoloGuessClock(session);
        }
        finally { session.Gate.Release(); }
    }

    public async Task<GameRoomDto> SelectClub(int clubId)
    {
        var room = FindRoomForConnection();
        await room.Gate.WaitAsync(Context.ConnectionAborted);
        try
        {
            if (room.Status != RoomStatus.Waiting || room.Player2 is null)
                throw new HubException("Both players must join before selecting clubs.");
            if (room.GameMode == "GuessPlayer") throw new HubException("Bu rejimdə klublar avtomatik açılır.");
            if (room.DeadlineUtc is { } deadline && deadline <= DateTimeOffset.UtcNow)
            {
                await ExpireClubSelectionAsync(room);
                throw new HubException("Club selection time expired.");
            }
            var playerIndex = GetPlayerIndex(room);
            var player = room.GetPlayer(playerIndex);
            if (player.LastClubId == clubId && player.ClubId != clubId)
                throw new HubException("You cannot choose the same club in consecutive rounds.");
            var clubExists = await db.Clubs.AsNoTracking()
                .AnyAsync(x => x.Id == clubId && x.IsSeniorTeam &&
                    (room.LeagueMode == "TopClubs" ? x.IsTopClub : room.AllowedLeagueIds.Length == 0 || room.AllowedLeagueIds.Contains(x.LeagueId!)), Context.ConnectionAborted);
            if (!clubExists) throw new HubException("Club was not found.");
            if (room.GameMode == "Random5" && room.RandomClubOptions?.All(x => x.Id != clubId) != false)
                throw new HubException("Bu raund üçün təqdim olunan klublardan birini seçin.");

            var other = room.GetPlayer(1 - playerIndex);
            if (other.ClubId == clubId) throw new HubException("Players must select different clubs.");
            player.ClubId = clubId;

            if (room.Player1.ClubId.HasValue && room.Player2.ClubId.HasValue)
            {
                var clubA = room.Player1.ClubId.Value;
                var clubB = room.Player2.ClubId.Value;
                if (!await HasUnusedValidPlayersAsync(room, Context.ConnectionAborted))
                {
                    if (!await HasAnyUnusedPlayersWithTwoClubsAsync(room, Context.ConnectionAborted))
                    {
                        await EndGameForNoPlayersAsync(room);
                        return ToDto(room);
                    }
                    await ResetClubSelectionAsync(room, incrementRound: false, resetTimeouts: false);
                    await Clients.Group(room.Code).SendAsync("ClubPairRejected", "NoUnusedSharedPlayer");
                    await Clients.Group(room.Code).SendAsync("RoomUpdated", ToDto(room));
                    return ToDto(room);
                }

                room.Player1.LastClubId = clubA;
                room.Player2.LastClubId = clubB;
                room.ClubSelectionTimeouts = 0;
                room.Status = RoomStatus.Playing;
                room.RoundNumber ??= 1;
                room.DeadlineUtc = DateTimeOffset.UtcNow.AddSeconds(room.AnswerSeconds);
                room.RoundStartedUtc = DateTimeOffset.UtcNow;
                ArmClock(room);
                await Clients.Group(room.Code).SendAsync("GameStarted", ToDto(room));
            }
            else
            {
                await Clients.Group(room.Code).SendAsync("RoomUpdated", ToDto(room));
            }
            return ToDto(room);
        }
        finally { room.Gate.Release(); }
    }

    public async Task SubmitAnswer(string answer, int roundNumber)
    {
        var room = FindRoomForConnection();
        await room.Gate.WaitAsync(Context.ConnectionAborted);
        try
        {
            if (room.Status != RoomStatus.Playing)
                throw new HubException("The game is not accepting answers.");
            if (roundNumber != room.RoundNumber)
                return; // A simultaneous answer may arrive after the other player's answer closed this round.

            if (room.DeadlineUtc is { } deadline && deadline <= DateTimeOffset.UtcNow)
            {
                await ExpireAnswerRoundAsync(room);
                return;
            }

            var playerIndex = GetPlayerIndex(room);

            var player = room.GetPlayer(playerIndex);
            AnswerValidationResult result;
            if (room.GameMode == "GuessPlayer")
            {
                if (player.GuessCooldownUntilUtc > DateTimeOffset.UtcNow)
                    throw new HubException("Növbəti cavab üçün bir az gözlə.");
                result = await _gameModes[GameMode.GuessPlayer].CheckAnswerAsync(new GameAnswerContext(answer,
                    ExpectedPlayerId: room.GuessPlayerId, ExpectedPlayerName: room.GuessPlayerName,
                    ExpectedAliases: room.GuessPlayerAliases), Context.ConnectionAborted);
                if (!result.IsValid)
                {
                    player.GuessCooldownUntilUtc = DateTimeOffset.UtcNow.AddSeconds(1);
                    await Clients.Caller.SendAsync("GuessAnswerRejected",
                        new { PlayerSlot = playerIndex + 1, player.GuessCooldownUntilUtc, room.RoundNumber });
                    await Clients.Group(room.Code).SendAsync("RoomUpdated", ToDto(room));
                }
            }
            else
            {
                result = await _gameModes[GameMode.ClubPair].CheckAnswerAsync(new GameAnswerContext(
                    answer, room.Player1.ClubId!.Value, room.Player2!.ClubId!.Value,
                    UsedPlayerIds: room.UsedPlayerIds), Context.ConnectionAborted);
            }

            if (!result.IsValid)
            {
                if (room.GameMode != "GuessPlayer")
                    await Clients.Caller.SendAsync("AnswerRejected",
                        new AnswerRejectedDto(result.Status.ToString(), false, null));
                return;
            }

            var playerId = result.PlayerId!.Value;
            if (room.GameMode != "GuessPlayer") room.UsedPlayerIds.Add(playerId);
            var pointsGained = room.GameMode == "GuessPlayer"
                ? _gameModes[GameMode.GuessPlayer].GetPoints(room.RevealedClubCount)
                : _gameModes[GameMode.ClubPair].GetPoints();
            player.Score += pointsGained;
            await Clients.Group(room.Code).SendAsync("AnswerAccepted",
                new AcceptedAnswerDto(playerIndex + 1, playerId, result.PlayerName!, player.Name, player.Score, pointsGained));
            var answeredAtUtc = DateTimeOffset.UtcNow;
            room.CompletedRounds.Add(new GameRoundRecord(room.RoundNumber ?? 1,
                room.Player1.ClubId, room.Player2!.ClubId, result.PlayerName, player.Name, answeredAtUtc,
                (int)Math.Max(0, (answeredAtUtc - room.RoundStartedUtc).TotalSeconds), pointsGained));

            if (room.GameMode == "GuessPlayer")
            {
                room.LastGuessPlayerName = result.PlayerName;
                room.LastGuessPlayerPhotoUrl = room.GuessPlayerPhotoUrl;
                room.LastGuessPlayerPhotoAttribution = room.GuessPlayerPhotoAttribution;
                room.LastGuessPlayerPhotoSourceUrl = room.GuessPlayerPhotoSourceUrl;
                StopClock(room);
                StopGuessRevealClock(room);
                room.CompletedGuessRounds++;
                if (room.CompletedGuessRounds >= GuessPlayerScoring.MultiplayerRounds)
                {
                    room.Status = RoomStatus.Ended;
                    room.Winner = room.Player1.Score == room.Player2!.Score ? null : room.Player1.Score > room.Player2.Score ? 0 : 1;
                    await PersistHistoryAsync(room);
                    var guessSnapshot = ToDto(room);
                    var guessWinner = room.Winner is { } guessWinnerIndex ? room.GetPlayer(guessWinnerIndex).Name : "Heç-heçə";
                    await Clients.Group(room.Code).SendAsync("GameEnded",
                        new GameEndedDto(room.Winner is { } winnerSlot ? winnerSlot + 1 : null, guessWinner, "GuessPlayerRoundsCompleted", guessSnapshot));
                }
                else
                {
                    await StartGuessPlayerRoundAsync(room, incrementRound: true, CancellationToken.None);
                    var nextSnapshot = ToDto(room);
                    await Clients.Group(room.Code).SendAsync("GuessRoundWon", new { PlayerSlot = playerIndex + 1, PlayerName = result.PlayerName, PlayerPhotoUrl = room.LastGuessPlayerPhotoUrl, pointsGained, nextSnapshot.RoundNumber });
                    await Clients.Group(room.Code).SendAsync("RoomUpdated", nextSnapshot);
                }
                return;
            }

            if (player.Score >= room.PointsToWin)
            {
                room.Status = RoomStatus.Ended;
                room.Winner = playerIndex;
                StopClock(room);
                await PersistHistoryAsync(room);
                var snapshot = ToDto(room);
                await Clients.Group(room.Code).SendAsync("GameEnded",
                    new GameEndedDto(playerIndex + 1, player.Name, "PointsTargetReached", snapshot));
                return;
            }

            await ResetClubSelectionAsync(room, incrementRound: true);
            await Clients.Group(room.Code).SendAsync("RoomUpdated", ToDto(room));
        }
        finally { room.Gate.Release(); }
    }

    public async Task<GameRoomDto> GetRoomState(string roomCode)
    {
        var room = FindRoom(roomCode);
        await room.Gate.WaitAsync(Context.ConnectionAborted);
        try
        {
            _ = GetPlayerIndex(room);
            return ToDto(room);
        }
        finally { room.Gate.Release(); }
    }

    public async Task Concede()
    {
        var room = FindRoomForConnection();
        await room.Gate.WaitAsync(Context.ConnectionAborted);
        try
        {
            if (room.Status is RoomStatus.Ended or RoomStatus.Closed || room.Player2 is null)
                throw new HubException("There is no active opponent to concede to.");

            var playerIndex = GetPlayerIndex(room);
            var winnerIndex = 1 - playerIndex;
            if (room.Status == RoomStatus.Playing) RecordUnansweredRound(room);
            room.Status = RoomStatus.Ended;
            room.Winner = winnerIndex;
            StopClock(room);
            await Clients.Group(room.Code).SendAsync("GameEnded",
                new GameEndedDto(winnerIndex + 1, room.GetPlayer(winnerIndex).Name, "Conceded", ToDto(room)));
            await PersistHistoryAsync(room);
        }
        finally { room.Gate.Release(); }
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (stateStore.Remove<SurvivalSession>($"survival:{Context.ConnectionId}", out var survival) && survival is not null)
        {
            try
            {
                await survival.Gate.WaitAsync();
                try
                {
                    if (survival.Status == "Playing")
                    {
                        survival.Status = "Ended";
                        survival.Result = "Disconnected";
                        await SaveSurvivalResultAsync(survival);
                    }
                }
                finally { survival.Gate.Release(); }
            }
            catch (Exception ex) { logger.LogWarning(ex, "Failed to save disconnected survival score."); }
        }
        if (stateStore.Remove<SoloGuessSession>($"guess-solo:{Context.ConnectionId}", out var soloGuess) && soloGuess is not null)
        {
            await soloGuess.Gate.WaitAsync();
            try
            {
                if (soloGuess.Status == "Playing" && soloGuess.Score > 0)
                {
                    soloGuess.Status = "Ended";
                    soloGuess.Result = "Disconnected";
                    soloGuess.Clock.Cancel();
                    try { await SaveGameResultAsync(soloGuess.UserId, "GuessPlayer", soloGuess.Score, soloGuess.RoundNumber - 1); }
                    catch (Exception ex) { logger.LogWarning(ex, "Failed to save disconnected solo guess-player result."); }
                }
            }
            finally { soloGuess.Gate.Release(); }
        }
        var room = stateStore.GetAll<GameRoom>().FirstOrDefault(x => x.HasConnection(Context.ConnectionId));
        if (room is not null)
        {
            await room.Gate.WaitAsync();
            try
            {
                var playerIndex = room.Player1.ConnectionId == Context.ConnectionId ? 0 : 1;
                var player = room.GetPlayer(playerIndex);
                player.Connected = false;

                if (room.Status == RoomStatus.Playing)
                {
                    RecordUnansweredRound(room);
                    room.Status = RoomStatus.Ended;
                    room.Winner = 1 - playerIndex;
                    StopClock(room);
                    await Clients.Group(room.Code).SendAsync("GameEnded",
                        new GameEndedDto(room.Winner.Value + 1, room.GetPlayer(room.Winner.Value).Name,
                            "OpponentDisconnected", ToDto(room)));
                    await PersistHistoryAsync(room);
                }
                else if (room.Status == RoomStatus.Waiting && playerIndex == 0)
                {
                    StopClock(room);
                    stateStore.Remove<GameRoom>($"room:{room.Code}", out _);
                    await Clients.Group(room.Code).SendAsync("RoomClosed", "HostDisconnected");
                }
                else if (room.Status == RoomStatus.Waiting)
                {
                    StopClock(room);
                    room.Player2 = null;
                    await Clients.Group(room.Code).SendAsync("RoomUpdated", ToDto(room));
                }
                else
                {
                    await Clients.Group(room.Code).SendAsync("RoomUpdated", ToDto(room));
                }
            }
            catch (Exception ex) { logger.LogWarning(ex, "Failed to update room after disconnect."); }
            finally { room.Gate.Release(); }
        }

        await base.OnDisconnectedAsync(exception);
    }

    private async Task<bool> StartSurvivalRoundAsync(SurvivalSession session, CancellationToken ct)
    {
        var pairs = await (from left in db.PlayerClubs.AsNoTracking()
            join right in db.PlayerClubs.AsNoTracking() on left.PlayerId equals right.PlayerId
            where left.ClubId < right.ClubId && !session.UsedPlayerIds.Contains(left.PlayerId) &&
                  left.Club.IsSeniorTeam && right.Club.IsSeniorTeam &&
                  (session.LeagueMode == "TopClubs" ? left.Club.IsTopClub : session.AllowedLeagueIds.Length == 0 || session.AllowedLeagueIds.Contains(left.Club.LeagueId!)) &&
                  (session.LeagueMode == "TopClubs" ? right.Club.IsTopClub : session.AllowedLeagueIds.Length == 0 || session.AllowedLeagueIds.Contains(right.Club.LeagueId!))
            select new { ClubAId = left.ClubId, ClubBId = right.ClubId })
            .Distinct().OrderBy(_ => EF.Functions.Random()).Take(500).ToListAsync(ct);

        foreach (var pair in pairs)
        {
            var key = $"{pair.ClubAId}:{pair.ClubBId}";
            if (session.UsedPairs.Contains(key)) continue;
            var clubs = await db.Clubs.AsNoTracking().Where(x => x.Id == pair.ClubAId || x.Id == pair.ClubBId)
            .Select(x => new FootballTrivia.Application.Catalog.ClubDto(x.Id, x.Name, x.LogoSourceUrl == null ? null : x.LogoUrl, x.Country, x.LeagueId, x.League == null ? null : x.League.Name, x.LogoAttribution, x.LogoSourceUrl))
                .ToListAsync(ct);
            if (clubs.Count != 2) continue;
            session.ClubA = clubs.Single(x => x.Id == pair.ClubAId);
            session.ClubB = clubs.Single(x => x.Id == pair.ClubBId);
            session.UsedPairs.Add(key);
            session.Status = "Playing";
            session.StartedAtUtc = DateTimeOffset.UtcNow;
            return true;
        }
        return false;
    }

    private async Task<string?> FindAnyUnusedAnswerAsync(int clubAId, int clubBId,
        IReadOnlySet<int> usedPlayerIds, CancellationToken ct) => await db.Players.AsNoTracking()
        .Where(player => !usedPlayerIds.Contains(player.Id) &&
            player.Clubs.Any(link => link.ClubId == clubAId && link.Club.IsSeniorTeam) &&
            player.Clubs.Any(link => link.ClubId == clubBId && link.Club.IsSeniorTeam))
        .Select(player => player.Name).FirstOrDefaultAsync(ct);

    private async Task SaveSurvivalResultAsync(SurvivalSession session)
    {
        db.GameResults.Add(new FootballTrivia.Domain.Entities.GameResult
        {
            UserId = session.UserId,
            Mode = "Survival",
            Score = session.Score,
            RoundsPlayed = Math.Max(0, session.RoundNumber - 1),
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(CancellationToken.None);
        if (string.IsNullOrWhiteSpace(session.UserId)) return;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "HighScores" ("UserId", "Mode", "Score", "AchievedAt")
            VALUES ({session.UserId}, {"Survival"}, {session.Score}, {DateTimeOffset.UtcNow})
            ON CONFLICT ("UserId", "Mode") DO UPDATE
            SET "Score" = EXCLUDED."Score", "AchievedAt" = EXCLUDED."AchievedAt"
            WHERE EXCLUDED."Score" > "HighScores"."Score"
            """, CancellationToken.None);
    }

    private async Task<GuessPlayerData?> PickGuessPlayerAsync(string[] allowedLeagueIds, CancellationToken ct,
        IReadOnlySet<int>? usedPlayerIds = null, string leagueMode = "Global")
    {
        async Task<List<int>> FindCandidatesAsync(string[] leagueIds) => await db.PlayerClubs.AsNoTracking()
            .Where(link => link.Club.IsSeniorTeam)
            .GroupBy(link => link.PlayerId)
                .Where(group => (usedPlayerIds == null || !usedPlayerIds.Contains(group.Key)) &&
                group.Where(link => link.Club.Name.Trim() != "" && link.Club.Name.ToLower() != "unknown")
                    .Select(link => link.ClubId).Distinct().Count() >= MinimumGuessCareerClubs &&
                (leagueMode == "TopClubs"
                    ? group.Where(link => link.Club.IsTopClub).Select(link => link.ClubId).Distinct().Count() >= MinimumGuessCareerClubs
                    : leagueIds.Length == 0 || group.Where(link => link.Club.LeagueId != null && leagueIds.Contains(link.Club.LeagueId)).Select(link => link.ClubId).Distinct().Count() >= MinimumGuessCareerClubs))
            .OrderBy(_ => EF.Functions.Random()).Select(group => group.Key).Take(80).ToListAsync(ct);

        // A selected league narrows which player may be picked, not the clubs revealed in that player's career.
        var candidateIds = await FindCandidatesAsync(allowedLeagueIds);
        foreach (var playerId in candidateIds)
        {
            var player = await db.Players.AsNoTracking().Where(x => x.Id == playerId)
                .Select(x => new { x.Id, x.Name, x.SearchAliases, PhotoUrl = x.PhotoSourceUrl == null ? null : x.PhotoUrl, x.PhotoAttribution, x.PhotoSourceUrl }).SingleAsync(ct);
            var career = await db.PlayerClubs.AsNoTracking().Where(link => link.PlayerId == playerId && link.Club.IsSeniorTeam &&
                    link.Club.Name.Trim() != "" && link.Club.Name.ToLower() != "unknown")
                .OrderBy(link => link.FromYear ?? int.MaxValue).ThenBy(link => link.ToYear ?? int.MaxValue).ThenBy(link => link.Club.Name)
                .Select(link => new FootballTrivia.Application.Catalog.ClubDto(link.ClubId, link.Club.Name, link.Club.LogoSourceUrl == null ? null : link.Club.LogoUrl,
                    link.Club.Country, link.Club.LeagueId, link.Club.League == null ? null : link.Club.League.Name, link.Club.LogoAttribution, link.Club.LogoSourceUrl))
                .ToListAsync(ct);
            var uniqueCareer = career.DistinctBy(x => x.Id).ToList();
            if (uniqueCareer.Count < 2) continue;
            var aliases = await db.PlayerAliases.AsNoTracking().Where(x => x.PlayerId == playerId).Select(x => x.Name).ToListAsync(ct);
            aliases.AddRange((player.SearchAliases ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            var surname = SearchNameNormalizer.Normalize(player.Name).Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
            if (!string.IsNullOrWhiteSpace(surname) && surname.Length >= 2 && surname != SearchNameNormalizer.Normalize(player.Name) &&
                !await db.Players.AsNoTracking().AnyAsync(other => other.Id != playerId && other.Clubs.Any(link => link.Club.IsSeniorTeam) &&
                    (other.SearchName == surname || other.SearchName.EndsWith(" " + surname) ||
                     db.PlayerAliases.Any(alias => alias.PlayerId == other.Id &&
                         (alias.NormalizedName == surname || alias.NormalizedName.EndsWith(" " + surname)))), ct))
                aliases.Add(surname);
            return new GuessPlayerData(player.Id, player.Name, player.PhotoUrl, player.PhotoAttribution, player.PhotoSourceUrl,
                aliases.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), uniqueCareer);
        }
        return null;
    }

    private async Task StartGuessPlayerRoundAsync(GameRoom room, bool incrementRound, CancellationToken ct)
    {
        var guess = await PickGuessPlayerAsync(room.AllowedLeagueIds, ct, room.UsedPlayerIds, room.LeagueMode)
            ?? throw new HubException("Bu seçimdə kifayət qədər klubda oynamış futbolçu tapılmadı.");
        room.UsedPlayerIds.Add(guess.PlayerId);
        room.GuessPlayerId = guess.PlayerId;
        room.GuessPlayerName = guess.PlayerName;
        room.GuessPlayerPhotoUrl = guess.PhotoUrl;
        room.GuessPlayerPhotoAttribution = guess.PhotoAttribution;
        room.GuessPlayerPhotoSourceUrl = guess.PhotoSourceUrl;
        room.GuessPlayerAliases = guess.Aliases;
        room.GuessCareerClubs = guess.Clubs;
        room.RevealedClubCount = 1;
        room.Player1.GuessCooldownUntilUtc = null;
        room.Player2!.GuessCooldownUntilUtc = null;
        room.RoundNumber = incrementRound ? (room.RoundNumber ?? 0) + 1 : 1;
        room.Status = RoomStatus.Playing;
        room.RoundStartedUtc = DateTimeOffset.UtcNow;
        room.DeadlineUtc = DateTimeOffset.UtcNow.AddSeconds(room.AnswerSeconds);
        ArmGuessRoomRevealClock(room);
        ArmClock(room);
    }

    private void ArmGuessRoomRevealClock(GameRoom room)
    {
        StopGuessRevealClock(room);
        var cts = new CancellationTokenSource();
        room.RevealCancellation = cts;
        _ = WatchGuessRoomRevealAsync(room, cts);
    }

    private void StopGuessRevealClock(GameRoom room)
    {
        var clock = room.RevealCancellation;
        room.RevealCancellation = null;
        clock?.Cancel();
    }

    private async Task WatchGuessRoomRevealAsync(GameRoom room, CancellationTokenSource clock)
    {
        try
        {
            while (!clock.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(room.RevealSeconds), clock.Token);
                await room.Gate.WaitAsync(clock.Token);
                try
                {
                    if (room.RevealCancellation != clock || room.Status != RoomStatus.Playing || room.GameMode != "GuessPlayer") return;
                    if (room.RevealedClubCount >= room.GuessCareerClubs.Count) return;
                    room.RevealedClubCount++;
                    await Clients.Group(room.Code).SendAsync("RoomUpdated", ToDto(room), clock.Token);
                }
                finally { room.Gate.Release(); }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { logger.LogWarning(ex, "Guess-player reveal timer failed for {RoomCode}.", room.Code); }
        finally { clock.Dispose(); }
    }

    private async Task<bool> StartSoloGuessRoundAsync(SoloGuessSession session, CancellationToken ct)
    {
        var guess = await PickGuessPlayerAsync(session.AllowedLeagueIds, ct, session.UsedPlayerIds, session.LeagueMode);
        if (guess is null) return false;
        session.UsedPlayerIds.Add(guess.PlayerId);
        session.PlayerId = guess.PlayerId;
        session.PlayerName = guess.PlayerName;
        session.PlayerPhotoUrl = guess.PhotoUrl;
        session.PlayerPhotoAttribution = guess.PhotoAttribution;
        session.PlayerPhotoSourceUrl = guess.PhotoSourceUrl;
        session.Aliases = guess.Aliases;
        session.CareerClubs = guess.Clubs;
        session.RevealedCount = 1;
        session.RoundStartedAtUtc = DateTimeOffset.UtcNow;
        session.DeadlineUtc = DateTimeOffset.UtcNow.AddSeconds(session.AnswerSeconds);
        session.NextRevealUtc = DateTimeOffset.UtcNow.AddSeconds(session.RevealSeconds);
        session.CooldownUntilUtc = null;
        session.Status = "Playing";
        return true;
    }

    private void RunSoloGuessClock(SoloGuessSession session)
    {
        session.Clock.Cancel();
        session.Clock.Dispose();
        session.Clock = new CancellationTokenSource();
        _ = WatchSoloGuessClockAsync(session, session.Clock);
    }

    private async Task WatchSoloGuessClockAsync(SoloGuessSession session, CancellationTokenSource clock)
    {
        try
        {
            while (!clock.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), clock.Token);
                await session.Gate.WaitAsync(clock.Token);
                try
                {
                    if (session.Clock != clock || session.Status != "Playing") return;
                    var now = DateTimeOffset.UtcNow;
                    if (session.DeadlineUtc <= now)
                    {
                        session.LastRoundPlayerName = session.PlayerName;
            session.LastRoundPlayerPhotoUrl = session.PlayerPhotoUrl;
            session.LastRoundPlayerPhotoAttribution = session.PlayerPhotoAttribution;
            session.LastRoundPlayerPhotoSourceUrl = session.PlayerPhotoSourceUrl;
                        await Clients.Client(session.ConnectionId).SendAsync("GuessSoloRoundTimedOut", new
                        {
                            PlayerName = session.PlayerName, PlayerPhotoUrl = session.PlayerPhotoUrl, session.RoundNumber
                        });
                        session.RoundNumber++;
                        if (session.RoundNumber > session.TotalRounds || !await StartSoloGuessRoundAsync(session, CancellationToken.None))
                        {
                            session.Status = "Ended";
                            session.Result = "Completed";
                            session.Clock.Cancel();
                            await SaveGameResultAsync(session.UserId, "GuessPlayer", session.Score, session.RoundNumber - 1);
                        }
                        await Clients.Client(session.ConnectionId).SendAsync("GuessPlayerUpdated", ToDto(session));
                        if (session.Status == "Ended") return;
                        continue;
                    }
                    if (session.NextRevealUtc <= now && session.RevealedCount < session.CareerClubs.Count)
                    {
                        session.RevealedCount++;
                        session.NextRevealUtc = now.AddSeconds(session.RevealSeconds);
                        await Clients.Client(session.ConnectionId).SendAsync("GuessPlayerUpdated", ToDto(session));
                    }
                }
                finally { session.Gate.Release(); }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { logger.LogWarning(ex, "Solo guess-player timer failed."); }
        finally { clock.Dispose(); }
    }

    private async Task SaveGameResultAsync(string? userId, string mode, int score, int rounds)
    {
        db.GameResults.Add(new FootballTrivia.Domain.Entities.GameResult
        {
            UserId = userId,
            Mode = mode,
            Score = score,
            RoundsPlayed = rounds,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(CancellationToken.None);
    }

    private static SurvivalStateDto ToDto(SurvivalSession session) => new(
        session.Status, session.RoundNumber, session.Score, session.ClubA!, session.ClubB!,
        session.StartedAtUtc, session.Result, session.CorrectPlayerName);

    private static GameResultDto ToDto(SoloGuessSession session) => new(
        session.Status, session.RoundNumber, session.TotalRounds, session.Score,
        session.CareerClubs.Take(session.RevealedCount).ToArray(), session.DeadlineUtc,
        session.CooldownUntilUtc, session.Result, session.CorrectPlayerName, session.CorrectPlayerPhotoUrl,
        session.LastRoundPlayerName, session.LastRoundPlayerPhotoUrl, session.CorrectPlayerPhotoAttribution,
        session.CorrectPlayerPhotoSourceUrl, session.LastRoundPlayerPhotoAttribution, session.LastRoundPlayerPhotoSourceUrl);

    private void ArmClock(GameRoom room)
    {
        var deadline = room.DeadlineUtc ?? throw new InvalidOperationException("Room deadline is missing.");
        var next = new CancellationTokenSource();
        var previous = room.ClockCancellation;
        room.ClockCancellation = next;
        previous?.Cancel();
        _ = WatchDeadlineAsync(room, deadline, next);
    }

    private void StopClock(GameRoom room)
    {
        var clock = room.ClockCancellation;
        room.ClockCancellation = null;
        room.DeadlineUtc = null;
        clock?.Cancel();
        StopGuessRevealClock(room);
    }

    private async Task WatchDeadlineAsync(GameRoom room, DateTimeOffset deadline, CancellationTokenSource clock)
    {
        try
        {
            var delay = deadline - DateTimeOffset.UtcNow;
            if (delay > TimeSpan.Zero) await Task.Delay(delay, clock.Token);
            await room.Gate.WaitAsync(clock.Token);
            try
            {
                if (room.ClockCancellation != clock || room.DeadlineUtc != deadline) return;
                if (room.Status == RoomStatus.Waiting && room.Player2 is not null)
                    await ExpireClubSelectionAsync(room);
                else if (room.Status == RoomStatus.Playing)
                    await ExpireAnswerRoundAsync(room);
            }
            finally { room.Gate.Release(); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { logger.LogWarning(ex, "Room timer failed for {RoomCode}.", room.Code); }
        finally { clock.Dispose(); }
    }

    private async Task ExpireClubSelectionAsync(GameRoom room)
    {
        if (room.GameMode == "Random5")
        {
            var first = room.Player1.ClubId;
            var second = room.Player2!.ClubId;
            var available = room.RandomClubOptions!.Where(x => x.Id != first && x.Id != second).ToList();
            if (first is null) first = available[RandomNumberGenerator.GetInt32(available.Count)].Id;
            if (second is null) second = room.RandomClubOptions.First(x => x.Id != first && x.Id != room.Player2.LastClubId).Id;
            room.Player1.ClubId = first; room.Player2.ClubId = second;
            await StartAnswerPhaseAsync(room);
            await hubContext.Clients.Group(room.Code).SendAsync("RandomClubsAutoAssigned", ToDto(room));
            await hubContext.Clients.Group(room.Code).SendAsync("GameStarted", ToDto(room));
            return;
        }
        room.ClubSelectionTimeouts++;
        if (room.ClubSelectionTimeouts >= 2)
        {
            room.Status = RoomStatus.Closed;
            StopClock(room);
            stateStore.Remove<GameRoom>($"room:{room.Code}", out _);
            await hubContext.Clients.Group(room.Code).SendAsync("RoomClosed", "ClubSelectionTimedOut");
            return;
        }

        room.DeadlineUtc = DateTimeOffset.UtcNow.AddSeconds(room.ClubSelectionSeconds);
        ArmClock(room);
        await hubContext.Clients.Group(room.Code).SendAsync("ClubSelectionTimedOut", 2 - room.ClubSelectionTimeouts);
        await hubContext.Clients.Group(room.Code).SendAsync("RoomUpdated", ToDto(room));
    }

    private async Task ExpireAnswerRoundAsync(GameRoom room)
    {
        if (room.GameMode == "GuessPlayer")
        {
            room.LastGuessPlayerName = room.GuessPlayerName;
            room.LastGuessPlayerPhotoUrl = room.GuessPlayerPhotoUrl;
            room.LastGuessPlayerPhotoAttribution = room.GuessPlayerPhotoAttribution;
            room.LastGuessPlayerPhotoSourceUrl = room.GuessPlayerPhotoSourceUrl;
            room.CompletedRounds.Add(new GameRoundRecord(room.RoundNumber ?? 1, null, null, null, null, null,
                room.AnswerSeconds, 0));
            room.CompletedGuessRounds++;
            StopGuessRevealClock(room);
            if (room.CompletedGuessRounds >= GuessPlayerScoring.MultiplayerRounds)
            {
                room.Status = RoomStatus.Ended;
                room.Winner = room.Player1.Score == room.Player2!.Score ? null : room.Player1.Score > room.Player2.Score ? 0 : 1;
                StopClock(room);
                await PersistHistoryAsync(room);
                var winnerName = room.Winner is { } winnerIndex ? room.GetPlayer(winnerIndex).Name : "Heç-heçə";
                await hubContext.Clients.Group(room.Code).SendAsync("GameEnded",
                    new GameEndedDto(room.Winner is { } slot ? slot + 1 : null, winnerName, "GuessPlayerRoundsCompleted", ToDto(room)));
            }
            else
            {
                await StartGuessPlayerRoundAsync(room, incrementRound: true, CancellationToken.None);
                await hubContext.Clients.Group(room.Code).SendAsync("GuessRoundTimedOut", new
                {
                    PlayerName = room.LastGuessPlayerName, PlayerPhotoUrl = room.LastGuessPlayerPhotoUrl, room.RoundNumber
                });
                await hubContext.Clients.Group(room.Code).SendAsync("RoomUpdated", ToDto(room));
            }
            return;
        }
        room.CompletedRounds.Add(new GameRoundRecord(room.RoundNumber ?? 1, room.Player1.ClubId, room.Player2!.ClubId,
            null, null, null, room.AnswerSeconds));
        await ResetClubSelectionAsync(room, incrementRound: true);
        await hubContext.Clients.Group(room.Code).SendAsync("RoundTimedOut", room.RoundNumber);
        await hubContext.Clients.Group(room.Code).SendAsync("RoomUpdated", ToDto(room));
    }

    private async Task<bool> HasUnusedValidPlayersAsync(GameRoom room, CancellationToken cancellationToken) =>
        await db.PlayerClubs.AsNoTracking()
            .Where(x => (x.ClubId == room.Player1.ClubId || x.ClubId == room.Player2!.ClubId) &&
                        !room.UsedPlayerIds.Contains(x.PlayerId))
            .GroupBy(x => x.PlayerId)
            .AnyAsync(group => group.Select(x => x.ClubId).Distinct().Count() == 2, cancellationToken);

    private async Task<bool> HasAnyUnusedPlayersWithTwoClubsAsync(GameRoom room, CancellationToken cancellationToken) =>
        await db.PlayerClubs.AsNoTracking()
            .Where(x => x.Club.IsSeniorTeam && !room.UsedPlayerIds.Contains(x.PlayerId))
            .GroupBy(x => x.PlayerId)
            .AnyAsync(group => group.Select(x => x.ClubId).Distinct().Count() >= 2, cancellationToken);

    private async Task ResetClubSelectionAsync(GameRoom room, bool incrementRound, bool resetTimeouts = true)
    {
        room.Status = RoomStatus.Waiting;
        room.Player1.ClubId = null;
        room.Player2!.ClubId = null;
        if (room.GameMode == "Random5") room.RandomClubOptions = await SelectRandomFiveAsync(room, CancellationToken.None);
        if (incrementRound) room.RoundNumber = (room.RoundNumber ?? 0) + 1;
        if (resetTimeouts) room.ClubSelectionTimeouts = 0;
        room.DeadlineUtc = DateTimeOffset.UtcNow.AddSeconds(room.ClubSelectionSeconds);
        ArmClock(room);
    }

    private async Task<string[]> ResolveLeagueFilterAsync(string mode, string? leagueId, CancellationToken ct)
    {
        if (mode == "Global") return [];
        if (mode == "TopClubs")
        {
            var leagueIds = await db.Clubs.AsNoTracking().Where(club => club.IsSeniorTeam && club.IsTopClub && club.LeagueId != null)
                .Select(club => club.LeagueId!).Distinct().ToArrayAsync(ct);
            if (leagueIds.Length == 0) throw new HubException("Top klublar siyahısı hələ hazırlanmayıb. Verilənlər bazası seed addımını tətbiq edin.");
            return leagueIds;
        }
        if (mode == "TopFive")
        {
            var leagues = await db.Leagues.AsNoTracking().Select(x => new { x.Id, x.IsTopFive }).ToListAsync(ct);
            return TopFiveLeagueSelection.Resolve(leagues.Select(x => (x.Id, x.IsTopFive)))
                ?? throw new HubException("Top 5 liqa məlumatları natamamdır. CSV məlumatlarını yenidən idxal edin.");
        }
        if (mode != "Custom" || string.IsNullOrWhiteSpace(leagueId) ||
            !await db.Leagues.AnyAsync(x => x.Id == leagueId.Trim(), ct))
            throw new HubException("Liqa seçimi etibarsızdır.");
        return [leagueId.Trim()];
    }

    private Task<int> EligibleClubCountAsync(string[] leagueIds, string leagueMode, CancellationToken ct) => db.Clubs.AsNoTracking()
        .CountAsync(x => x.IsSeniorTeam && (leagueMode == "TopClubs" ? x.IsTopClub : leagueIds.Length == 0 || leagueIds.Contains(x.LeagueId!)), ct);

    private async Task<List<FootballTrivia.Application.Catalog.ClubDto>> SelectRandomFiveAsync(GameRoom room, CancellationToken ct)
    {
        var clubIds = await db.Clubs.AsNoTracking().Where(x => x.IsSeniorTeam &&
                (room.LeagueMode == "TopClubs" ? x.IsTopClub : room.AllowedLeagueIds.Length == 0 || room.AllowedLeagueIds.Contains(x.LeagueId!)) &&
                !room.UsedRandomClubIds.Contains(x.Id) && x.Id != room.Player1.LastClubId && (room.Player2 == null || x.Id != room.Player2.LastClubId))
            .OrderByDescending(x => x.Players.Count).ThenBy(x => x.Id).Take(500)
            .Select(x => x.Id).ToArrayAsync(ct);
        if (clubIds.Length < 5 && room.PreviousRandomClubSet.Count == 0)
            throw new HubException("Bu liqada təsadüfi 5 klub rejimi üçün kifayət qədər əsas komanda yoxdur.");
        var memberships = await db.PlayerClubs.AsNoTracking().Where(x => clubIds.Contains(x.ClubId) && !room.UsedPlayerIds.Contains(x.PlayerId))
            .Select(x => new { x.PlayerId, x.ClubId }).ToListAsync(ct);
        var byPlayer = memberships.GroupBy(x => x.PlayerId).Where(g => g.Select(x => x.ClubId).Distinct().Count() > 1).ToArray();
        var edges = new HashSet<(int, int)>();
        foreach (var group in byPlayer)
        {
            var members = group.Select(x => x.ClubId).Distinct().ToArray();
            for (var i = 0; i < members.Length; i++) for (var j = i + 1; j < members.Length; j++)
                edges.Add((Math.Min(members[i], members[j]), Math.Max(members[i], members[j])));
        }
        var selected = FootballTrivia.Application.Games.RandomFiveClubSelection.TrySelect(clubIds, edges);
        // If fresh clubs cannot form a solvable set, reuse older clubs while excluding the immediately previous set.
        if (selected is null && room.PreviousRandomClubSet.Count > 0)
        {
            var previousSet = room.PreviousRandomClubSet.ToHashSet();
            var fallbackIds = await db.Clubs.AsNoTracking().Where(x => x.IsSeniorTeam &&
                    (room.LeagueMode == "TopClubs" ? x.IsTopClub : room.AllowedLeagueIds.Length == 0 || room.AllowedLeagueIds.Contains(x.LeagueId!)) &&
                    !previousSet.Contains(x.Id) && x.Id != room.Player1.LastClubId && (room.Player2 == null || x.Id != room.Player2.LastClubId))
                .OrderByDescending(x => x.Players.Count).ThenBy(x => x.Id).Take(500).Select(x => x.Id).ToArrayAsync(ct);
            var fallbackMemberships = await db.PlayerClubs.AsNoTracking().Where(x => fallbackIds.Contains(x.ClubId) && !room.UsedPlayerIds.Contains(x.PlayerId))
                .Select(x => new { x.PlayerId, x.ClubId }).ToListAsync(ct);
            var fallbackEdges = new HashSet<(int, int)>();
            foreach (var group in fallbackMemberships.GroupBy(x => x.PlayerId))
            {
                var memberIds = group.Select(x => x.ClubId).Distinct().ToArray();
                for (var i = 0; i < memberIds.Length; i++) for (var j = i + 1; j < memberIds.Length; j++)
                    fallbackEdges.Add((Math.Min(memberIds[i], memberIds[j]), Math.Max(memberIds[i], memberIds[j])));
            }
            selected = FootballTrivia.Application.Games.RandomFiveClubSelection.TrySelect(fallbackIds, fallbackEdges);
        }
        if (selected is null) throw new HubException("Bu liqa və raund üçün ortaq futbolçulu 5 klub kombinasiyası tapılmadı. Başqa liqa və ya klassik rejimi seçin.");
        var selectedIds = selected.ToArray();
        if (selectedIds.Order().SequenceEqual(room.PreviousRandomClubSet.Order()))
            throw new HubException("Yeni və həll oluna bilən klub dəsti tapılmadı. Başqa liqa seçin.");
        room.PreviousRandomClubSet = selectedIds.ToHashSet();
        room.UsedRandomClubIds.UnionWith(selectedIds);
        return await db.Clubs.AsNoTracking().Where(x => selectedIds.Contains(x.Id))
                .Select(x => new FootballTrivia.Application.Catalog.ClubDto(x.Id, x.Name, x.LogoSourceUrl == null ? null : x.LogoUrl, x.Country, x.LeagueId, x.League == null ? null : x.League.Name, x.LogoAttribution, x.LogoSourceUrl))
            .ToListAsync(ct);
    }

    private Task StartAnswerPhaseAsync(GameRoom room)
    {
        room.Player1.LastClubId = room.Player1.ClubId;
        room.Player2!.LastClubId = room.Player2.ClubId;
        room.ClubSelectionTimeouts = 0;
        room.Status = RoomStatus.Playing;
        room.RoundNumber ??= 1;
        room.DeadlineUtc = DateTimeOffset.UtcNow.AddSeconds(room.AnswerSeconds);
        room.RoundStartedUtc = DateTimeOffset.UtcNow;
        ArmClock(room);
        return Task.CompletedTask;
    }

    private async Task EndGameForNoPlayersAsync(GameRoom room)
    {
        RecordUnansweredRound(room, 0);
        room.Status = RoomStatus.Ended;
        room.Winner = room.Player1.Score == room.Player2!.Score
            ? null
            : room.Player1.Score > room.Player2.Score ? 0 : 1;
        StopClock(room);
        await PersistHistoryAsync(room);
        var winnerSlot = room.Winner is { } winner ? winner + 1 : (int?)null;
        var winnerName = room.Winner is { } index ? room.GetPlayer(index).Name : "Heç-heçə";
        await hubContext.Clients.Group(room.Code).SendAsync("GameEnded",
            new GameEndedDto(winnerSlot, winnerName, "NoPlayersRemaining", ToDto(room)));
    }

    private static void RecordUnansweredRound(GameRoom room, int? elapsedSeconds = null)
    {
        if (room.Player1.ClubId is null || room.Player2?.ClubId is null) return;
        var elapsed = elapsedSeconds ?? (int)Math.Max(0, (DateTimeOffset.UtcNow - room.RoundStartedUtc).TotalSeconds);
        room.CompletedRounds.Add(new GameRoundRecord(room.RoundNumber ?? 1, room.Player1.ClubId,
            room.Player2.ClubId, null, null, null, elapsed));
    }

    private async Task PersistHistoryAsync(GameRoom room)
    {
        if (room.HistorySaved || string.IsNullOrWhiteSpace(room.Player1.UserId) || string.IsNullOrWhiteSpace(room.Player2?.UserId)) return;
        room.HistorySaved = true;
        var player1First = string.CompareOrdinal(room.Player1.UserId, room.Player2.UserId) <= 0;
        db.GameHistories.Add(new FootballTrivia.Domain.Entities.GameHistory
        {
            Player1UserId = player1First ? room.Player1.UserId : room.Player2.UserId!,
            Player2UserId = player1First ? room.Player2.UserId! : room.Player1.UserId,
            CreatedAt = DateTimeOffset.UtcNow,
            RoomCode = room.Code,
            Mode = room.GameMode,
            LeagueFilterJson = JsonSerializer.Serialize(room.AllowedLeagueIds),
            Player1Score = player1First ? room.Player1.Score : room.Player2.Score,
            Player2Score = player1First ? room.Player2.Score : room.Player1.Score,
            WinnerSlot = room.Winner is null ? null : (player1First ? room.Winner : 1 - room.Winner) + 1,
            RoundsJson = JsonSerializer.Serialize(room.CompletedRounds, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        });
        try { await db.SaveChangesAsync(CancellationToken.None); }
        catch (Exception ex) { room.HistorySaved = false; logger.LogError(ex, "Could not persist game history for room {RoomCode}.", room.Code); }
    }

    private GameRoom FindRoomForConnection() =>
        stateStore.GetAll<GameRoom>().FirstOrDefault(x => x.HasConnection(Context.ConnectionId))
        ?? throw new HubException("You have not joined a room.");

    private GameRoom FindRoom(string? roomCode) =>
        roomCode is not null && stateStore.Get<GameRoom>($"room:{roomCode.Trim().ToUpperInvariant()}") is { } room
            ? room : throw new HubException("Room was not found.");

    private int GetPlayerIndex(GameRoom room) => room.Player1.ConnectionId == Context.ConnectionId
        ? 0
        : room.Player2?.ConnectionId == Context.ConnectionId
            ? 1
            : throw new HubException("You are not a member of this room.");

    private static string ValidateName(string? value)
    {
        var name = value?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 24)
            throw new HubException("Display name must contain 1 to 24 characters.");
        return name;
    }

    private static string CreateCode() => new(Enumerable.Range(0, 6)
        .Select(_ => Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]).ToArray());

    private static GameRoomDto ToDto(GameRoom room) => new(
        room.Code, room.Status.ToString(), room.PointsToWin, room.ClubSelectionSeconds,
        room.AnswerSeconds, room.RoundNumber,
        Math.Min(2, room.ClubSelectionTimeouts + 1), room.DeadlineUtc,
        room.CurrentTurn is null ? null : room.CurrentTurn + 1,
        room.Winner is null ? null : room.Winner + 1,
        ToDto(room.Player1), room.Player2 is null ? null : ToDto(room.Player2),
        room.GameMode, room.LeagueMode, room.AllowedLeagueIds, room.RandomClubOptions, room.LeagueName,
        room.GameMode == "GuessPlayer" ? room.GuessCareerClubs.Take(room.RevealedClubCount).ToArray() : null, room.RevealSeconds,
        room.Status == RoomStatus.Ended ? room.GuessPlayerName : room.LastGuessPlayerName,
        room.Status == RoomStatus.Ended ? room.GuessPlayerPhotoUrl : room.LastGuessPlayerPhotoUrl,
        room.Status == RoomStatus.Ended ? room.GuessPlayerPhotoAttribution : room.LastGuessPlayerPhotoAttribution,
        room.Status == RoomStatus.Ended ? room.GuessPlayerPhotoSourceUrl : room.LastGuessPlayerPhotoSourceUrl);

    private static GamePlayerDto ToDto(GamePlayer player) =>
        new(player.Name, player.ClubId, player.Score, player.Connected, player.LastClubId, player.GuessCooldownUntilUtc);

    private enum RoomStatus { Waiting, Playing, Ended, Closed }

    private sealed class GameRoom(
        string code, int pointsToWin, int clubSelectionSeconds, int answerSeconds, GamePlayer player1,
        string gameMode, string leagueMode, string[] allowedLeagueIds, string leagueName, int revealSeconds)
    {
        public string Code { get; } = code;
        public int PointsToWin { get; } = pointsToWin;
        public int ClubSelectionSeconds { get; } = clubSelectionSeconds;
        public int AnswerSeconds { get; } = answerSeconds;
        public int RevealSeconds { get; } = revealSeconds;
        public string GameMode { get; } = gameMode;
        public string LeagueMode { get; } = leagueMode;
        public string LeagueName { get; } = leagueName;
        public string[] AllowedLeagueIds { get; } = allowedLeagueIds;
        public List<FootballTrivia.Application.Catalog.ClubDto> RandomClubOptions { get; set; } = [];
        public HashSet<int> PreviousRandomClubSet { get; set; } = [];
        public HashSet<int> UsedRandomClubIds { get; } = [];
        public List<GameRoundRecord> CompletedRounds { get; } = [];
        public List<FootballTrivia.Application.Catalog.ClubDto> GuessCareerClubs { get; set; } = [];
        public int? GuessPlayerId { get; set; }
        public string? GuessPlayerName { get; set; }
        public string? GuessPlayerPhotoUrl { get; set; }
        public string? GuessPlayerPhotoAttribution { get; set; }
        public string? GuessPlayerPhotoSourceUrl { get; set; }
        public string[] GuessPlayerAliases { get; set; } = [];
        public string? LastGuessPlayerName { get; set; }
        public string? LastGuessPlayerPhotoUrl { get; set; }
        public string? LastGuessPlayerPhotoAttribution { get; set; }
        public string? LastGuessPlayerPhotoSourceUrl { get; set; }
        public int RevealedClubCount { get; set; }
        public int CompletedGuessRounds { get; set; }
        public CancellationTokenSource? RevealCancellation { get; set; }
        public bool HistorySaved { get; set; }
        public DateTimeOffset RoundStartedUtc { get; set; } = DateTimeOffset.UtcNow;
        public GamePlayer Player1 { get; } = player1;
        public GamePlayer? Player2 { get; set; }
        public RoomStatus Status { get; set; } = RoomStatus.Waiting;
        public int? CurrentTurn { get; set; }
        public int? RoundNumber { get; set; }
        public int ClubSelectionTimeouts { get; set; }
        public DateTimeOffset? DeadlineUtc { get; set; }
        public CancellationTokenSource? ClockCancellation { get; set; }
        public int? Winner { get; set; }
        public HashSet<int> UsedPlayerIds { get; } = [];
        public SemaphoreSlim Gate { get; } = new(1, 1);

        public GamePlayer GetPlayer(int index) => index == 0 ? Player1 : Player2!;
        public bool HasConnection(string connectionId) =>
            Player1.ConnectionId == connectionId || Player2?.ConnectionId == connectionId;
    }

    private sealed class GamePlayer(string name, string connectionId, string? userId = null)
    {
        public string Name { get; } = name;
        public string ConnectionId { get; } = connectionId;
        public int? ClubId { get; set; }
        public int? LastClubId { get; set; }
        public int Score { get; set; }
        public bool Connected { get; set; } = true;
        public string? UserId { get; set; } = userId;
        public DateTimeOffset? GuessCooldownUntilUtc { get; set; }
    }

    private sealed record GameRoundRecord(int RoundNumber, int? Club1Id, int? Club2Id,
        string? CorrectPlayerName, string? AnsweredBy, DateTimeOffset? AnsweredAtUtc, int TimeTakenSeconds = 0, int PointsGained = 0);

    private const int MinimumGuessCareerClubs = 2;
    private sealed record GuessPlayerData(int PlayerId, string PlayerName, string? PhotoUrl,
        string? PhotoAttribution, string? PhotoSourceUrl, string[] Aliases,
        List<FootballTrivia.Application.Catalog.ClubDto> Clubs);

    private sealed class SurvivalSession(string connectionId, string? userId, string name, string[] allowedLeagueIds, string leagueMode)
    {
        public string ConnectionId { get; } = connectionId;
        public string? UserId { get; } = userId;
        public string Name { get; } = name;
        public string[] AllowedLeagueIds { get; } = allowedLeagueIds;
        public string LeagueMode { get; } = leagueMode;
        public HashSet<string> UsedPairs { get; } = new(StringComparer.Ordinal);
        public HashSet<int> UsedPlayerIds { get; } = [];
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public CancellationTokenSource Clock { get; } = new();
        public FootballTrivia.Application.Catalog.ClubDto? ClubA { get; set; }
        public FootballTrivia.Application.Catalog.ClubDto? ClubB { get; set; }
        public string Status { get; set; } = "Waiting";
        public int RoundNumber { get; set; } = 1;
        public int Score { get; set; }
        public DateTimeOffset? StartedAtUtc { get; set; }
        public string? Result { get; set; }
        public string? CorrectPlayerName { get; set; }
    }

    private sealed class SoloGuessSession(string connectionId, string? userId, string name,
        string[] allowedLeagueIds, int revealSeconds, int answerSeconds, string leagueMode)
    {
        public string ConnectionId { get; } = connectionId;
        public string? UserId { get; } = userId;
        public string Name { get; } = name;
        public string[] AllowedLeagueIds { get; } = allowedLeagueIds;
        public string LeagueMode { get; } = leagueMode;
        public int RevealSeconds { get; } = revealSeconds;
        public int AnswerSeconds { get; } = answerSeconds;
        public int TotalRounds { get; } = 10;
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public HashSet<int> UsedPlayerIds { get; } = [];
        public CancellationTokenSource Clock { get; set; } = new();
        public string Status { get; set; } = "Waiting";
        public int RoundNumber { get; set; } = 1;
        public int Score { get; set; }
        public int PlayerId { get; set; }
        public string PlayerName { get; set; } = "";
        public string? PlayerPhotoUrl { get; set; }
        public string? PlayerPhotoAttribution { get; set; }
        public string? PlayerPhotoSourceUrl { get; set; }
        public string[] Aliases { get; set; } = [];
        public List<FootballTrivia.Application.Catalog.ClubDto> CareerClubs { get; set; } = [];
        public int RevealedCount { get; set; }
        public DateTimeOffset? DeadlineUtc { get; set; }
        public DateTimeOffset? NextRevealUtc { get; set; }
        public DateTimeOffset? RoundStartedAtUtc { get; set; }
        public DateTimeOffset? CooldownUntilUtc { get; set; }
        public string? Result { get; set; }
        public string? CorrectPlayerName { get; set; }
        public string? CorrectPlayerPhotoUrl { get; set; }
        public string? LastRoundPlayerName { get; set; }
        public string? LastRoundPlayerPhotoUrl { get; set; }
        public string? CorrectPlayerPhotoAttribution { get; set; }
        public string? CorrectPlayerPhotoSourceUrl { get; set; }
        public string? LastRoundPlayerPhotoAttribution { get; set; }
        public string? LastRoundPlayerPhotoSourceUrl { get; set; }
    }
}
