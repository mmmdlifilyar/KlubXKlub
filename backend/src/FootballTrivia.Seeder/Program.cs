using FootballTrivia.Domain.Entities;
using FootballTrivia.Application.Catalog;
using FootballTrivia.Infrastructure.Persistence;
using FootballTrivia.Seeder;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

var options = ParseArgs(args);
var configuration = new ConfigurationBuilder()
    .AddUserSecrets<SeederMarker>(optional: true)
    .Build();
var connection = options.GetValueOrDefault("connection")
    ?? configuration.GetConnectionString("FootballTrivia")
    ?? Environment.GetEnvironmentVariable("ConnectionStrings__FootballTrivia");
if (string.IsNullOrWhiteSpace(connection))
    throw new ArgumentException("Set ConnectionStrings:FootballTrivia in API User Secrets, set ConnectionStrings__FootballTrivia, or pass --connection.");
var hasPlayers = options.ContainsKey("players");
var hasClubs = options.ContainsKey("clubs");
var auditOnly = options.ContainsKey("audit");
var migrateOnly = options.ContainsKey("migrate-only");
var importImages = options.ContainsKey("images");
var seedTopClubsOnly = options.ContainsKey("seed-top-clubs-only");
var hasLinks = options.ContainsKey("transfers") || options.ContainsKey("player-clubs") ||
               options.ContainsKey("appearances");
if (!auditOnly && !migrateOnly && !importImages && !seedTopClubsOnly && ((hasPlayers && !hasClubs) || (!hasPlayers && !hasClubs && !hasLinks)))
    throw new ArgumentException("Provide --players and --clubs for an initial import, --clubs alone to refresh club/league metadata, or a relationship file such as --appearances for an existing database.");

var dbOptions = new DbContextOptionsBuilder<FootballTriviaDbContext>().UseNpgsql(connection).Options;
await using var db = new FootballTriviaDbContext(dbOptions);
if (auditOnly)
{
    if (!await db.Database.CanConnectAsync()) throw new InvalidOperationException("Database is not reachable.");
    await RunAuditAsync(db);
    return;
}
if (migrateOnly)
{
    await db.Database.MigrateAsync();
    Console.WriteLine("Database migrations applied. No career or player rows were deleted.");
    return;
}
if (seedTopClubsOnly)
{
    await db.Database.MigrateAsync();
    await SeedTopClubPoolAsync(db);
    return;
}
if (importImages)
{
    await db.Database.MigrateAsync();
    var root = Path.GetFullPath(options.GetValueOrDefault("image-root") ?? Path.Combine("backend", "src", "FootballTrivia.Api", "wwwroot", "images"));
    var limit = int.TryParse(options.GetValueOrDefault("image-limit"), out var parsedLimit) ? Math.Clamp(parsedLimit, 1, 5000) : 100;
    await using var imageTransaction = await db.Database.BeginTransactionAsync();
    await WikimediaImageImporter.ImportAsync(db, root, limit);
    await imageTransaction.CommitAsync();
    return;
}
await db.Database.MigrateAsync();
await using var transaction = await db.Database.BeginTransactionAsync();

if (options.TryGetValue("leagues", out var leaguePath)) await ImportLeagues(db, leaguePath);
if (hasClubs) await EnsureLeaguesFromClubs(db, options["clubs"]);

var playerCount = hasPlayers ? await ImportPlayers(db, options["players"]) : 0;
var clubCount = hasClubs ? await ImportClubs(db, options["clubs"]) : 0;
if (hasClubs) await SeedTopClubPoolAsync(db);
var clubAliasPath = options.GetValueOrDefault("club-aliases") ?? Path.Combine("data", "club-aliases.csv");
var aliasCount = File.Exists(clubAliasPath) ? await ImportClubAliases(db, clubAliasPath) : 0;
var linkCount = 0;
if (options.TryGetValue("transfers", out var transfersPath))
    linkCount += await ImportTransfers(db, transfersPath);
if (options.TryGetValue("player-clubs", out var playerClubsPath))
    linkCount += await ImportPlayerClubs(db, playerClubsPath);
if (options.TryGetValue("appearances", out var appearancesPath))
    linkCount += await ImportAppearances(db, appearancesPath);

await db.Database.ExecuteSqlRawAsync("SELECT setval(pg_get_serial_sequence('\"Players\"', 'Id'), COALESCE(MAX(\"Id\"), 1), COUNT(*) > 0) FROM \"Players\";");
await db.Database.ExecuteSqlRawAsync("SELECT setval(pg_get_serial_sequence('\"Clubs\"', 'Id'), COALESCE(MAX(\"Id\"), 1), COUNT(*) > 0) FROM \"Clubs\";");
await transaction.CommitAsync();
Console.WriteLine($"Import complete. Players added/updated: {playerCount}; " +
    $"clubs added/updated: {clubCount}; aliases added: {aliasCount}; player-club links added: {linkCount}. Existing rows were preserved.");

static async Task RunAuditAsync(FootballTriviaDbContext db)
{
    var playerCount = await db.Players.CountAsync();
    var clubCount = await db.Clubs.CountAsync();
    var leagueCount = await db.Leagues.CountAsync();
    var careerCount = await db.PlayerClubs.CountAsync();
    var orphanCareers = await db.PlayerClubs.CountAsync(link => !db.Clubs.Any(club => club.Id == link.ClubId));
    var badClubNames = await db.Clubs.CountAsync(club => club.Name.Trim() == "" || club.Name.ToLower() == "unknown");
    var unknownClubCareerRows = await db.PlayerClubs.CountAsync(link => link.Club.Name.ToLower() == "unknown");
    var noCareerPlayers = await db.Players.CountAsync(player => !player.Clubs.Any());
    var eligiblePlayers = await db.PlayerClubs.Where(link => link.Club.IsSeniorTeam && link.Club.Name != "" &&
            link.Club.Name.ToLower() != "unknown")
        .GroupBy(link => link.PlayerId)
        .CountAsync(group => group.Select(link => link.ClubId).Distinct().Count() >= 2);
    var fewerThanTwo = playerCount - eligiblePlayers;
    var noLeague = await db.Clubs.CountAsync(club => club.LeagueId == null);
    var seniorNoLeague = await db.Clubs.CountAsync(club => club.LeagueId == null && club.IsSeniorTeam);
    var nonSeniorNoLeague = noLeague - seniorNoLeague;
    var youthReserve = await db.Clubs.CountAsync(club => !club.IsSeniorTeam);
    var nationalTeams = await db.Clubs.CountAsync(club => club.Name.ToLower().Contains("national team") ||
        club.Name.ToLower().Contains("nationalmannschaft") || club.Name.ToLower().Contains("national-team"));
    var repeatedClubPairs = await db.PlayerClubs.GroupBy(link => new { link.PlayerId, link.ClubId })
        .Where(group => group.Count() > 1)
        .Select(group => new { group.Key.PlayerId, group.Key.ClubId, Rows = group.Count(),
            UndatedRows = group.Count(link => link.FromYear == null && link.ToYear == null),
            DatedRows = group.Count(link => link.FromYear != null || link.ToYear != null) })
        .ToListAsync();
    var repeatedSpells = repeatedClubPairs.Count;
    var repeatedPairsWithUndatedLegacyRow = repeatedClubPairs.Count(pair => pair.UndatedRows > 0);
    var redundantUndatedRows = repeatedClubPairs.Where(pair => pair.UndatedRows > 0 && pair.DatedRows > 0).Sum(pair => pair.UndatedRows);
    var genericLeagueNames = await db.Leagues.CountAsync(league => league.Name.ToLower().StartsWith("liqa "));
    var leaguesWithoutCountry = await db.Leagues.CountAsync(league => league.Country.Trim() == "");

    var duplicateClubGroupCount = await db.Clubs.Where(club => club.SearchName != "")
        .GroupBy(club => club.SearchName).CountAsync(group => group.Count() > 1);
    var samePlayerNameGroupCount = await db.Players.Where(player => player.SearchName != "")
        .GroupBy(player => player.SearchName).CountAsync(group => group.Count() > 1);
    var duplicatePlayerAliasGroupCount = await db.Players.Where(player => player.SearchAliases != null && player.SearchAliases != "")
        .GroupBy(player => player.SearchAliases).CountAsync(group => group.Count() > 1);
    var duplicateClubGroups = await db.Clubs.Where(club => club.SearchName != "")
        .GroupBy(club => club.SearchName).Select(group => new { Key = group.Key, Count = group.Count() })
        .Where(group => group.Count > 1).OrderByDescending(group => group.Count).Take(10).ToListAsync();
    var duplicatePlayerGroups = await db.Players.Where(player => player.SearchAliases != null && player.SearchAliases != "")
        .GroupBy(player => player.SearchAliases!).Select(group => new { Key = group.Key, Count = group.Count() })
        .Where(group => group.Count > 1).OrderByDescending(group => group.Count).Take(10).ToListAsync();
    var duplicateClubKeys = duplicateClubGroups.Select(group => group.Key).ToArray();
    var duplicatePlayerKeys = duplicatePlayerGroups.Select(group => group.Key).ToArray();
    var duplicateClubExamples = await db.Clubs.Where(club => duplicateClubKeys.Contains(club.SearchName))
        .OrderBy(club => club.SearchName).ThenBy(club => club.Id)
        .Select(club => $"{club.SearchName}: {club.Id} {club.Name}").Take(20).ToListAsync();
    var duplicatePlayerExamples = await db.Players.Where(player => duplicatePlayerKeys.Contains(player.SearchAliases!))
        .OrderBy(player => player.SearchAliases).ThenBy(player => player.Id)
        .Select(player => $"{player.SearchAliases}: {player.Id} {player.Name}").Take(20).ToListAsync();
    var unknownClubExamples = await db.Clubs.Where(club => club.Name.Trim() == "" || club.Name.ToLower() == "unknown")
        .OrderBy(club => club.Id).Select(club => $"{club.Id}: '{club.Name}' (liqa: {club.LeagueId ?? "yoxdur"})")
        .Take(10).ToListAsync();
    var youthExamples = await db.Clubs.Where(club => !club.IsSeniorTeam).OrderBy(club => club.Name)
        .Select(club => $"{club.Id}: {club.Name} (liqa: {club.LeagueId ?? "yoxdur"})").Take(12).ToListAsync();
    var nationalExamples = await db.Clubs.Where(club => club.Name.ToLower().Contains("national team") ||
            club.Name.ToLower().Contains("nationalmannschaft") || club.Name.ToLower().Contains("national-team"))
        .OrderBy(club => club.Name).Select(club => $"{club.Id}: {club.Name}").Take(10).ToListAsync();
    var noLeagueExamples = await db.Clubs.Where(club => club.LeagueId == null).OrderBy(club => club.Name)
        .Select(club => $"{club.Id}: {club.Name}").Take(10).ToListAsync();
    var genericLeagueExamples = await db.Leagues.Where(league => league.Name.ToLower().StartsWith("liqa "))
        .OrderBy(league => league.Id).Select(league => $"{league.Id}: {league.Name}").Take(10).ToListAsync();
    var repeatedPairExamples = await db.PlayerClubs.GroupBy(link => new { link.PlayerId, link.ClubId })
        .Where(group => group.Count() > 1).OrderBy(group => group.Key.PlayerId).ThenBy(group => group.Key.ClubId)
        .Select(group => $"player {group.Key.PlayerId}, club {group.Key.ClubId}, rows {group.Count()}").Take(10).ToListAsync();

    Console.WriteLine("DATABASE AUDIT (read-only; no migrations or data changes)");
    Console.WriteLine($"Players={playerCount}; Clubs={clubCount}; Leagues={leagueCount}; PlayerClubs={careerCount}");
    Console.WriteLine($"Missing-club career rows={orphanCareers}; empty/Unknown club names={badClubNames}; career rows linked to Unknown={unknownClubCareerRows}");
    Console.WriteLine($"Players with no career rows={noCareerPlayers}; players with <2 distinct valid senior clubs={fewerThanTwo}; eligible (>=2)={eligiblePlayers}");
    Console.WriteLine($"Duplicate normalized club-name groups={duplicateClubGroupCount} (top examples below); same normalized player-name groups={samePlayerNameGroupCount} (name collisions, not proof of duplicate identity)");
    Console.WriteLine($"Players sharing an identical full alias string={duplicatePlayerAliasGroupCount} (potential duplicate candidates only; no automatic merge)");
    Console.WriteLine($"Clubs without league={noLeague} (senior={seniorNoLeague}, non-senior={nonSeniorNoLeague}); generic 'Liqa <id>' names={genericLeagueNames}; leagues without country={leaguesWithoutCountry}");
    Console.WriteLine($"Youth/reserve/non-senior clubs={youthReserve}; national-team name matches={nationalTeams}");
    Console.WriteLine($"Player/club pairs with multiple career rows={repeatedSpells}; pairs with an undated row={repeatedPairsWithUndatedLegacyRow}; undated rows with a dated counterpart={redundantUndatedRows}. Repeated spells can be legitimate; League.Rank is absent for all {leagueCount} leagues");
    WriteExamples("Empty/Unknown clubs", unknownClubExamples);
    WriteExamples("Clubs without league", noLeagueExamples);
    WriteExamples("Generic league names", genericLeagueExamples);
    WriteExamples("Non-senior clubs", youthExamples);
    WriteExamples("Likely national teams", nationalExamples);
    WriteExamples("Duplicate club names (same normalized SearchName)", duplicateClubExamples);
    WriteExamples("Potential player duplicates (identical full alias string)", duplicatePlayerExamples);
    WriteExamples("Player/club pairs with multiple rows", repeatedPairExamples);
}

static async Task SeedTopClubPoolAsync(FootballTriviaDbContext db)
{
    var leagues = new (string Id, int Rank, string Name, string Country)[]
    {
        ("GB1", 1, "Premier League", "England"), ("ES1", 2, "La Liga", "Spain"),
        ("IT1", 3, "Serie A", "Italy"), ("L1", 4, "Bundesliga", "Germany"),
        ("FR1", 5, "Ligue 1", "France"), ("PO1", 6, "Primeira Liga", "Portugal"),
        ("NL1", 7, "Eredivisie", "Netherlands"), ("BE1", 8, "Belgian Pro League", "Belgium"),
        ("TR1", 9, "Süper Lig", "Türkiye"), ("SA1", 10, "Saudi Pro League", "Saudi Arabia")
    };
    var clubs = new (string LeagueId, int ClubId, int Order)[]
    {
        ("GB1",281,1),("GB1",11,2),("GB1",631,3),("GB1",31,4),("GB1",985,5),("GB1",148,6),
        ("ES1",418,1),("ES1",131,2),("ES1",13,3),("ES1",681,4),("ES1",621,5),("ES1",1049,6),
        ("IT1",46,1),("IT1",5,2),("IT1",506,3),("IT1",6195,4),("IT1",800,5),("IT1",1025,6),
        ("L1",27,1),("L1",15,2),("L1",16,3),("L1",23826,4),("L1",24,5),("L1",79,6),
        ("FR1",583,1),("FR1",162,2),("FR1",1041,3),("FR1",244,4),("FR1",1082,5),("FR1",417,6),
        ("PO1",294,1),("PO1",336,2),("PO1",720,3),
        ("NL1",383,1),("NL1",234,2),("NL1",610,3),
        ("BE1",2282,1),("BE1",1184,2),("BE1",58,3),
        ("TR1",36,1),("TR1",141,2),("TR1",114,3),
        ("SA1",1114,1),("SA1",18544,2),("SA1",8023,3)
    };

    await db.Clubs.Where(x => x.IsTopClub).ExecuteUpdateAsync(update => update
        .SetProperty(x => x.IsTopClub, false).SetProperty(x => x.TopClubOrder, (int?)null));
    foreach (var league in leagues)
    {
        var entity = await db.Leagues.FindAsync(league.Id);
        if (entity is null) continue;
        entity.Name = league.Name;
        entity.Country = league.Country;
        entity.Rank = league.Rank;
        entity.IsTopFive = league.Rank <= 5;
    }
    await db.SaveChangesAsync();

    var seeded = 0;
    foreach (var club in clubs)
        seeded += await db.Clubs.Where(x => x.Id == club.ClubId && x.LeagueId == club.LeagueId && x.IsSeniorTeam)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.IsTopClub, true)
                .SetProperty(x => x.TopClubOrder, (int?)club.Order));

    var poolCount = await db.Clubs.CountAsync(x => x.IsTopClub && x.IsSeniorTeam);
    Console.WriteLine($"Curated Top klublar pool: {poolCount}/{clubs.Length} clubs marked (rank 1–5: 6 each; rank 6–10: 3 each). Missing or mismatched club IDs are preserved and skipped.");
    if (seeded == 0) Console.WriteLine("No curated clubs matched. Confirm clubs.csv is imported with league IDs GB1/ES1/IT1/L1/FR1/PO1/NL1/BE1/TR1/SA1.");
}

static void WriteExamples(string title, IReadOnlyList<string> rows)
{
    Console.WriteLine($"{title} examples:");
    if (rows.Count == 0) { Console.WriteLine("  (none)"); return; }
    foreach (var row in rows) Console.WriteLine($"  {row}");
}

static async Task<int> ImportPlayers(FootballTriviaDbContext db, string path)
{
    using var csv = new CsvTable(path);
    csv.Require("player_id", "id"); csv.Require("name", "player_name");
    var batch = new List<Player>(1000);
    var count = 0;
    foreach (var row in csv.ReadRows())
    {
        if (!int.TryParse(csv.Value(row, "player_id", "id"), out var id) ||
            csv.Value(row, "name", "player_name") is not { Length: > 0 } name) continue;
        var fullName = csv.Value(row, "full_name", "fullName");
        var marketValue = long.TryParse(csv.Value(row, "current_mv", "market_value"),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedMarketValue)
            ? parsedMarketValue
            : (long?)null;
        batch.Add(new Player { Id = id, Name = name, SearchName = SearchNameNormalizer.Normalize(name), SearchAliases = BuildAliases(name, fullName),
            MarketValue = marketValue,
            Nationality = csv.Value(row, "country_of_citizenship", "nationality", "citizenship_1"),
            PhotoUrl = csv.Value(row, "image_url", "photo_url") });
        if (batch.Count == 1000) { count += await UpsertPlayers(db, batch); batch.Clear(); }
    }
    if (batch.Count > 0) count += await UpsertPlayers(db, batch);
    return count;
}

static async Task<int> UpsertPlayers(FootballTriviaDbContext db, List<Player> batch)
{
    var ids = batch.Select(x => x.Id).Distinct().ToArray();
    var existing = await db.Players.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
    foreach (var player in batch)
    {
        if (existing.TryGetValue(player.Id, out var current))
        {
            current.Name = player.Name;
            current.SearchName = player.SearchName;
            current.SearchAliases = player.SearchAliases ?? current.SearchAliases;
            current.MarketValue = player.MarketValue ?? current.MarketValue;
            current.Nationality = player.Nationality ?? current.Nationality;
            current.PhotoUrl = player.PhotoUrl ?? current.PhotoUrl;
        }
        else db.Players.Add(player);
    }
    await db.SaveChangesAsync();
    var playerRecords = await db.Players.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, x.SearchAliases }).ToListAsync();
    var existingAliases = await db.PlayerAliases.Where(x => ids.Contains(x.PlayerId))
        .Select(x => new { x.PlayerId, x.NormalizedName }).ToListAsync();
    var aliasKeys = existingAliases.Select(x => (x.PlayerId, x.NormalizedName)).ToHashSet();
    foreach (var record in playerRecords)
    foreach (var alias in (record.SearchAliases ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).DistinctBy(SearchNameNormalizer.Normalize))
    {
        var normalized = SearchNameNormalizer.Normalize(alias);
        if (normalized.Length > 0 && aliasKeys.Add((record.Id, normalized)))
            db.PlayerAliases.Add(new PlayerAlias { PlayerId = record.Id, Name = alias, NormalizedName = normalized });
    }
    await db.SaveChangesAsync(); db.ChangeTracker.Clear();
    return batch.Count;
}

static async Task<int> ImportClubs(FootballTriviaDbContext db, string path)
{
    using var csv = new CsvTable(path);
    csv.Require("club_id", "id"); csv.Require("name", "club_name");
    var leagues = await db.Leagues.AsNoTracking().Select(x => new { x.Id, x.SourceId }).ToListAsync();
    var leagueMap = leagues.SelectMany(x => new[] { x.Id, x.SourceId }.Where(y => !string.IsNullOrWhiteSpace(y))
        .Select(y => (Id: y!.Trim().ToUpperInvariant(), LeagueId: x.Id))).ToDictionary(x => x.Id, x => x.LeagueId);
    var batch = new List<Club>(1000);
    var count = 0;
    foreach (var row in csv.ReadRows())
    {
        if (!int.TryParse(csv.Value(row, "club_id", "id"), out var id) || id <= 0 ||
            csv.Value(row, "name", "club_name") is not { Length: > 0 } name ||
            string.IsNullOrWhiteSpace(name) || name.Trim().Equals("unknown", StringComparison.OrdinalIgnoreCase)) continue;
        var domesticCompetitionId = csv.Value(row, "domestic_competition_id", "league_id", "id_current_league");
        var leagueKey = domesticCompetitionId?.Trim().ToUpperInvariant();
        batch.Add(new Club { Id = id, Name = name, SearchName = SearchNameNormalizer.Normalize(name),
            LeagueId = leagueKey is not null && leagueMap.TryGetValue(leagueKey, out var mappedLeague) ? mappedLeague : null,
            IsSeniorTeam = !IsNonSeniorClub(name),
            Country = csv.Value(row, "country", "country_of_club"),
            LogoUrl = csv.Value(row, "logo_url", "logo") });
        if (batch.Count == 1000) { count += await UpsertClubs(db, batch); batch.Clear(); }
    }
    if (batch.Count > 0) count += await UpsertClubs(db, batch);
    return count;
}

static async Task EnsureLeaguesFromClubs(FootballTriviaDbContext db, string path)
{
    using var csv = new CsvTable(path);
    csv.Require("club_id", "id"); csv.Require("name", "club_name");
    var ids = csv.ReadRows().Select(row => csv.Value(row, "domestic_competition_id", "league_id", "id_current_league"))
        .Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => MapLeagueId(value!))
        .Where(id => id.Length is > 0 and <= 16).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    var existing = await db.Leagues.Select(x => new { x.Id, x.SourceId }).ToListAsync();
    var known = existing.SelectMany(x => new[] { x.Id, x.SourceId }.Where(value => !string.IsNullOrWhiteSpace(value)))
        .Select(value => value!.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
    foreach (var id in ids.Where(id => known.Add(id)))
    {
        var seed = GetLeagueSeed(id);
        db.Leagues.Add(new League { Id = id, Name = seed?.Name ?? $"Liqa {id}",
            Country = seed?.Country ?? "Ölkə göstərilməyib", IsTopFive = seed.HasValue && seed.Value.Rank <= 5,
            Rank = seed?.Rank });
    }
    await db.SaveChangesAsync();
    db.ChangeTracker.Clear();
}

static async Task<int> UpsertClubs(FootballTriviaDbContext db, List<Club> batch)
{
    var ids = batch.Select(x => x.Id).Distinct().ToArray();
    var validLeagueIds = (await db.Leagues.Select(x => x.Id).ToListAsync()).ToHashSet();
    var existing = await db.Clubs.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
    foreach (var club in batch)
    {
        if (club.LeagueId is not null && !validLeagueIds.Contains(club.LeagueId)) club.LeagueId = null;
        if (existing.TryGetValue(club.Id, out var current))
        {
            current.Name = club.Name;
            current.SearchName = club.SearchName;
            if (club.LeagueId is not null) current.LeagueId = club.LeagueId;
            current.IsSeniorTeam = club.IsSeniorTeam;
            current.Country = club.Country ?? current.Country;
            current.LogoUrl = club.LogoUrl ?? current.LogoUrl;
        }
        else db.Clubs.Add(club);
    }
    await db.SaveChangesAsync(); db.ChangeTracker.Clear();
    return batch.Count;
}

static async Task<int> ImportTransfers(FootballTriviaDbContext db, string path)
{
    using var csv = new CsvTable(path);
    csv.Require("player_id");
    csv.Require("from_club_id", "left_club_id");
    csv.Require("to_club_id", "joined_club_id");
    var rows = ReadMembershipRows(csv, transfers: true);
    return await ImportMembershipRows(db, rows);
}

static async Task<int> ImportPlayerClubs(FootballTriviaDbContext db, string path)
{
    using var csv = new CsvTable(path);
    csv.Require("player_id"); csv.Require("club_id");
    return await ImportMembershipRows(db, ReadMembershipRows(csv, transfers: false));
}

static async Task<int> ImportAppearances(FootballTriviaDbContext db, string path)
{
    using var csv = new CsvTable(path);
    csv.Require("player_id"); csv.Require("player_club_id");
    return await ImportMembershipRows(db, ReadAppearanceRows(csv));
}

static IEnumerable<PlayerClub> ReadAppearanceRows(CsvTable csv)
{
    foreach (var row in csv.ReadRows())
        if (int.TryParse(csv.Value(row, "player_id"), out var playerId) &&
            int.TryParse(csv.Value(row, "player_club_id"), out var clubId) && clubId > 0)
            yield return new PlayerClub { PlayerId = playerId, ClubId = clubId };
}

static IEnumerable<PlayerClub> ReadMembershipRows(CsvTable csv, bool transfers)
{
    foreach (var row in csv.ReadRows())
    {
        if (!int.TryParse(csv.Value(row, "player_id"), out var playerId)) continue;
        var clubColumns = transfers
            ? new[] { new[] { "from_club_id", "left_club_id" }, new[] { "to_club_id", "joined_club_id" } }
            : new[] { new[] { "club_id" } };
        foreach (var aliases in clubColumns.Select((value, index) => (value, index)))
        {
            if (!int.TryParse(csv.Value(row, aliases.value), out var clubId) || clubId <= 0) continue;
            var transferYear = transfers ? ParseYear(csv.Value(row, "year", "transfer_year")) : null;
            int? from = transfers
                ? aliases.index == 0 && transferYear.HasValue ? transferYear.Value - 1 : transferYear
                : ParseYear(csv.Value(row, "from_year", "start_year"));
            int? to = transfers
                ? aliases.index == 0 ? transferYear : null
                : ParseYear(csv.Value(row, "to_year", "end_year"));
            if (from.HasValue && to.HasValue && from > to) continue;
            yield return new PlayerClub { PlayerId = playerId, ClubId = clubId, FromYear = from, ToYear = to };
        }
    }
}

static async Task<int> ImportMembershipRows(FootballTriviaDbContext db, IEnumerable<PlayerClub> source)
{
    var batch = new List<PlayerClub>(1000);
    var count = 0;
    foreach (var link in source)
    {
        batch.Add(link);
        if (batch.Count == 1000) { count += await SaveLinks(db, batch); batch.Clear(); }
    }
    if (batch.Count > 0) count += await SaveLinks(db, batch);
    return count;
}

static async Task<int> SaveLinks(FootballTriviaDbContext db, List<PlayerClub> batch)
{
    if (batch.All(x => x.FromYear.HasValue))
    {
        var links = batch.DistinctBy(x => (x.PlayerId, x.ClubId, x.FromYear, x.ToYear)).ToArray();
        var rows = new List<string>(links.Length);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        for (var index = 0; index < links.Length; index++)
        {
            var link = links[index];
            var p = index * 4;
            rows.Add($"(@p{p}, @p{p + 1}, @p{p + 2}, @p{p + 3})");
            AddParameter(command, $"p{p}", link.PlayerId);
            AddParameter(command, $"p{p + 1}", link.ClubId);
            AddParameter(command, $"p{p + 2}", link.FromYear!.Value);
            AddParameter(command, $"p{p + 3}", link.ToYear);
        }
        command.CommandText = $"""
            INSERT INTO "PlayerClubs" ("PlayerId", "ClubId", "FromYear", "ToYear")
            SELECT DISTINCT v."PlayerId", v."ClubId", v."FromYear", v."ToYear"
            FROM (VALUES {string.Join(",", rows)}) AS v("PlayerId", "ClubId", "FromYear", "ToYear")
            INNER JOIN "Players" p ON p."Id" = v."PlayerId"
            INNER JOIN "Clubs" c ON c."Id" = v."ClubId"
            ON CONFLICT ("PlayerId", "ClubId", "FromYear", "ToYear") DO NOTHING;
            """;
        return await command.ExecuteNonQueryAsync();
    }

    var playerIds = batch.Select(x => x.PlayerId).Distinct().ToArray();
    var clubIds = batch.Select(x => x.ClubId).Distinct().ToArray();
    var players = (await db.Players.Where(x => playerIds.Contains(x.Id)).Select(x => x.Id).ToListAsync()).ToHashSet();
    var clubs = (await db.Clubs.Where(x => clubIds.Contains(x.Id)).Select(x => x.Id).ToListAsync()).ToHashSet();
    var candidates = batch.Where(x => players.Contains(x.PlayerId) && clubs.Contains(x.ClubId))
        .DistinctBy(x => (x.PlayerId, x.ClubId, x.FromYear, x.ToYear)).ToList();
    var existing = await db.PlayerClubs.Where(x => playerIds.Contains(x.PlayerId) && clubIds.Contains(x.ClubId))
        .Select(x => new { x.PlayerId, x.ClubId, x.FromYear, x.ToYear }).ToListAsync();
    var keys = existing.Select(x => (x.PlayerId, x.ClubId, x.FromYear, x.ToYear)).ToHashSet();
    var added = 0;
    foreach (var link in candidates)
        if (keys.Add((link.PlayerId, link.ClubId, link.FromYear, link.ToYear)))
        { db.PlayerClubs.Add(link); added++; }
    await db.SaveChangesAsync(); db.ChangeTracker.Clear();
    return added;
}

static void AddParameter(System.Data.Common.DbCommand command, string name, int? value)
{
    var parameter = command.CreateParameter();
    parameter.ParameterName = name;
    parameter.DbType = System.Data.DbType.Int32;
    parameter.Value = value.HasValue ? value.Value : DBNull.Value;
    command.Parameters.Add(parameter);
}

static int? ParseYear(string? value) => int.TryParse(value, out var year) ? year : null;

static string? BuildAliases(string name, string? fullName)
{
    var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if (!string.IsNullOrWhiteSpace(fullName) && !string.Equals(name, fullName, StringComparison.OrdinalIgnoreCase))
        aliases.Add(fullName.Trim());

    var normalized = Normalize(name + " " + fullName);
    if (normalized.Contains("lionel messi")) aliases.UnionWith(["Messi", "Leo Messi", "La Pulga"]);
    if (normalized.Contains("cristiano ronaldo")) aliases.UnionWith(["Ronaldo", "CR7"]);
    if (normalized.Contains("ronaldo de assis") || normalized.Contains("ronaldinho"))
        aliases.UnionWith(["Ronaldinho", "Dinho", "Ronaldinho Gaucho"]);
    if (normalized.Contains("ronaldo nazario") || normalized.Contains("ronaldo nazario de lima"))
        aliases.UnionWith(["Ronaldo Nazario", "R9", "El Fenomeno"]);
    if (normalized.Contains("zlatan ibrahimovic")) aliases.UnionWith(["Zlatan", "Ibra"]);
    return aliases.Count == 0 ? null : string.Join('|', aliases);
}

static string Normalize(string value)
{
    var decomposed = value.ToLowerInvariant().Normalize(NormalizationForm.FormD);
    var result = new StringBuilder(decomposed.Length);
    foreach (var character in decomposed)
        if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            result.Append(character);
    return result.ToString().Normalize(NormalizationForm.FormC);
}

static string MapLeagueId(string value) => value.Trim().ToUpperInvariant() switch
{
    "GB1" => "GB1", "ES1" => "ES1", "IT1" => "IT1", "L1" => "L1", "FR1" => "FR1",
    _ => value.Trim().ToUpperInvariant()
};

static (int Rank, string Name, string Country)? GetLeagueSeed(string id) => id.ToUpperInvariant() switch
{
    "GB1" => (1, "Premier League", "England"),
    "ES1" => (2, "La Liga", "Spain"),
    "IT1" => (3, "Serie A", "Italy"),
    "L1" => (4, "Bundesliga", "Germany"),
    "FR1" => (5, "Ligue 1", "France"),
    "PO1" => (6, "Primeira Liga", "Portugal"),
    "NL1" => (7, "Eredivisie", "Netherlands"),
    "BE1" => (8, "Belgian Pro League", "Belgium"),
    "TR1" => (9, "Süper Lig", "Türkiye"),
    "SA1" => (10, "Saudi Pro League", "Saudi Arabia"),
    _ => null
};

static string? MapLeagueName(string name) => SearchNameNormalizer.Normalize(name) switch
{
    var value when value.Contains("premier league") => "GB1",
    var value when value.Contains("la liga") || value.Contains("primera division") => "ES1",
    var value when value.Contains("serie a") => "IT1",
    var value when value.Contains("bundesliga") => "L1",
    var value when value.Contains("ligue 1") => "FR1",
    _ => null
};

static async Task<int> ImportLeagues(FootballTriviaDbContext db, string path)
{
    using var csv = new CsvTable(path);
    csv.Require("league_id", "id", "domestic_competition_id");
    csv.Require("name", "league", "name_in_english");
    var count = 0;
    foreach (var row in csv.ReadRows())
    {
        var sourceId = csv.Value(row, "league_id", "id", "domestic_competition_id")?.Trim().ToUpperInvariant() ?? "";
        var name = csv.Value(row, "name", "league", "name_in_english");
        if (sourceId.Length is 0 or > 32 || string.IsNullOrWhiteSpace(name)) continue;
        var id = MapLeagueName(name) ?? MapLeagueId(sourceId);
        if (id.Length > 16) continue;
        var league = await db.Leagues.FindAsync(id) ?? await db.Leagues.SingleOrDefaultAsync(x => x.SourceId == sourceId);
        if (league is null) { league = new League { Id = id }; db.Leagues.Add(league); }
        if (sourceId != id) league.SourceId = sourceId;
        league.Name = name.Trim();
        league.Country = csv.Value(row, "country", "country_name") ?? league.Country ?? "";
        var seed = GetLeagueSeed(id);
        league.Rank = seed?.Rank ?? league.Rank;
        league.IsTopFive = league.Rank is >= 1 and <= 5;
        count++;
    }
    await db.SaveChangesAsync(); db.ChangeTracker.Clear();
    return count;
}

static async Task<int> ImportClubAliases(FootballTriviaDbContext db, string path)
{
    using var csv = new CsvTable(path);
    csv.Require("club_name", "name"); csv.Require("aliases", "alias");
    var clubs = await db.Clubs.AsNoTracking().Select(x => new { x.Id, x.Name, x.SearchName,
        Popularity = x.Players.Select(link => link.PlayerId).Distinct().Count() }).ToListAsync();
    var existing = await db.ClubAliases.AsNoTracking().Select(x => new { x.ClubId, x.NormalizedName }).ToListAsync();
    var keys = existing.Select(x => (x.ClubId, x.NormalizedName)).ToHashSet();
    var count = 0;
    foreach (var row in csv.ReadRows())
    {
        var clubName = csv.Value(row, "club_name", "name");
        var normalizedClub = SearchNameNormalizer.Normalize(clubName);
        if (normalizedClub.Length == 0) continue;
        var club = clubs.Select(x => new { Data = x, Rank = SearchNameNormalizer.Rank(normalizedClub, x.SearchName) })
            .Where(x => x.Rank > 0).OrderByDescending(x => x.Rank).ThenByDescending(x => x.Data.Popularity)
            .ThenBy(x => x.Data.Id).Select(x => x.Data).FirstOrDefault();
        if (club is null) continue;
        foreach (var alias in (csv.Value(row, "aliases", "alias") ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var normalized = SearchNameNormalizer.Normalize(alias);
            if (normalized.Length == 0 || !keys.Add((club.Id, normalized))) continue;
            db.ClubAliases.Add(new ClubAlias { ClubId = club.Id, Name = alias, NormalizedName = normalized });
            if (++count % 500 == 0) { await db.SaveChangesAsync(); db.ChangeTracker.Clear(); }
        }
    }
    await db.SaveChangesAsync(); db.ChangeTracker.Clear();
    return count;
}

static bool IsNonSeniorClub(string name) => Regex.IsMatch(name,
    @"(?:\bRetired\b|\bU[\s-]?(?:15|16|17|18|19|20|21|23)\b|\bUnder[\s-]?(?:15|16|17|18|19|20|21|23)\b|\b(?:youth|academy|reserves?)\b|\b(?:II|III|B|C)(?:\s+team)?\s*$|\bB[- ]team\b|\bJong\s+\w+|\b(?:Real Madrid Castilla|Barcelona Atl[eè]tic|Atl[eé]tico Madrileñ[oa]|Bilbao Athletic|Celta Fortuna|Real Betis Deportivo|Juventus Next Gen)\b)",
    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

static Dictionary<string, string> ParseArgs(string[] args)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < args.Length; i++)
    {
        if (!args[i].StartsWith("--") || i + 1 >= args.Length)
            throw new ArgumentException($"Invalid argument: {args[i]}");
        result[args[i][2..]] = args[++i];
    }
    return result;
}

internal sealed class SeederMarker { }
