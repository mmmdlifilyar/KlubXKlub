# FootballTrivia CSV seeder

Import the Transfermarkt CSV files into the PostgreSQL database. The importer reads CSV rows incrementally, writes in batches, updates players/clubs by source ID, skips duplicate player-club links, and applies EF migrations before importing.

## Transfermarkt input

Use `players.csv`, `clubs.csv`, and `transfers.csv` from the same dataset release. Expected columns and accepted aliases:

| File | Required columns | Optional columns |
|---|---|---|
| players | `player_id`, `name` | `full_name`, `current_mv`, `country_of_citizenship`, `image_url` |
| clubs | `club_id`, `name` | `country` / `country_of_club`, `logo_url` |
| transfers | `player_id`, `from_club_id`, `to_club_id` | — |
| appearances | `player_id`, `player_club_id` | — |
| SPTD transfers | `player_id`, `from_club_id` or `left_club_id`, `to_club_id` or `joined_club_id` | — |

Transfer rows establish that the player was associated with both clubs. Appearance rows establish the club the player represented in a match and can recover links not present in transfer history. Neither source reliably provides full registration intervals here, so these links have null `FromYear` and `ToYear`. If you have a normalized `player_clubs.csv` with `player_id`, `club_id`, and optional `from_year` / `to_year`, import it to retain known years. Multiple relationship files can be passed in one import.

## Run

PowerShell:

```powershell
dotnet run --project backend/src/FootballTrivia.Seeder -- `
  --players data/raw/players.csv.gz `
  --clubs data/raw/clubs.csv.gz `
  --transfers data/raw/transfers.csv.gz `
  --appearances data/raw/appearances.csv.gz
```

The seeder reads the same `ConnectionStrings:FootballTrivia` User Secret configured for the API. Alternatively, set `ConnectionStrings__FootballTrivia` in the environment or pass a connection string with `--connection`. On the initial import, provide both `--players` and `--clubs`. To add more historical club links to an already seeded database, run with only `--appearances data/raw/appearances.csv.gz` (or another relationship source). Each run first applies migrations, including the league/search/history schema. The included `data/club-aliases.csv` is imported automatically when that relative path exists; pass `--club-aliases path.csv` to use another file. Its columns are `club_name,aliases`, with aliases separated by `|`.

SPTD's `id_current_league` field (and the standard Transfermarkt competition ID columns) maps to the five seeded league IDs when available. Other IDs get a visible placeholder such as `Liqa L2`, so the club keeps a league relationship and can be filtered. To replace placeholders with full names/countries, provide a league CSV using `--leagues path.csv` with `league_id` and `name` columns (optional `country`); import leagues before clubs in the same run. Empty source IDs remain unassigned. The `Retired` pseudo-club is kept in the database but excluded from gameplay as a non-team.

## Historical source (SPTD)

The earlier Transfermarkt snapshot is not a complete career-history source. For broader historical coverage, use the Soccer Player Transfer Dataset (SPTD), which reports transfers from 1870–2024 across 108 countries. Download its player, club, and transfer CSV tables from the [Kaggle dataset page](https://www.kaggle.com/ds/5637669) and place them under `data/raw/sptd/`. SPTD transfer fields `left_club_id` and `joined_club_id` are accepted as aliases for `from_club_id` and `to_club_id`; player and club IDs are retained as source IDs.

Import the SPTD tables into the existing database:

```powershell
dotnet run --project backend/src/FootballTrivia.Seeder -- `
  --players data/raw/sptd/players.csv `
  --clubs data/raw/sptd/clubs.csv `
  --transfers data/raw/sptd/transfers.csv
```

The SPTD article reports 3M+ transfer records, 850K+ players, and 12K+ clubs. Its transfer edges provide evidence for both clubs in each recorded move; duplicate player-club links are collapsed by the importer. The importer keeps youth/reserve clubs and players too; it does not delete existing player, club, or relationship rows. The database marks likely youth/reserve clubs by name; autocomplete and game club selection only show likely senior teams, and player search requires at least one senior-club link. Search ranks clubs by distinct player links and players by source market value, then senior-club history breadth. Records not shown in autocomplete remain stored. If the player CSV has `full_name`, it is indexed as an additional search alias. A few well-known aliases (for example, CR7 and Ronaldinho) are added when the source player name identifies the player. The data is not proof of perfect or exhaustive careers: source records may contain omissions, loan spells, and club-name/identity quirks. The Kaggle data card declares MIT; the SPTD descriptor article is CC BY 4.0. Preserve source attribution when redistributing derived data. Gameplay continues to use the local database only.

To refresh full names/market values and restore any source rows or links omitted by an earlier filtered import, run the importer with the same SPTD release. It upserts the player and club source IDs, adds missing links, and keeps existing links; it does not delete rows. Importing all transfer rows can take several minutes:

```powershell
dotnet run --project backend/src/FootballTrivia.Seeder -- `
  --players data/raw/sptd/players.csv `
  --clubs data/raw/sptd/clubs.csv `
  --transfers data/raw/sptd/transfers.csv
```

The CSV files must use comma separators and UTF-8 encoding. Plain `.csv` and gzip-compressed `.csv.gz` files are supported. Source IDs are preserved, so all files must come from the same dataset release. The importer skips relationship rows whose player or club ID is absent from the imported player/club tables. Dataset-specific licensing and attribution terms still apply.

For the new search indexes to include the existing catalog, rerun the same `--players` and `--clubs` import after the migration; the importer updates normalized names and adds aliases without deleting data. Random-5 rooms only start when the server can build a five-club set where every pair has an unused shared player. The server returns a clear room-creation error if the selected league cannot produce that set.
