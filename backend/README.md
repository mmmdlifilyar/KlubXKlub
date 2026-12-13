# Backend hesabları və OAuth

API Development mühitində başladıqda yeni `AccountFriendsAndSearchAliases` EF migration-ını avtomatik tətbiq edir. Migration mövcud oyunçu/klub cədvəllərini saxlayır, Identity cədvəllərini, dostluq əlaqələrini və oyunçu axtarış aliaslarını əlavə edir. Əl ilə tətbiq etmək üçün .NET 8 `dotnet-ef` qlobal alətini quraşdırıb kök qovluqdan işlədin:

```powershell
dotnet tool install --global dotnet-ef --version 8.0.11
dotnet ef database update `
  --project backend/src/FootballTrivia.Infrastructure `
  --startup-project backend/src/FootballTrivia.Seeder
```

## Google girişi

1. Google Cloud Console-da OAuth consent screen qurun və **Web application** tipli OAuth Client ID yaradın.
2. Authorized redirect URI kimi `https://localhost:58268/signin-google` əlavə edin.
3. API-ni başladan eyni PowerShell pəncərəsində dəyərləri mühit dəyişənlərinə yazın:

```powershell
$env:Authentication__Google__ClientId = "GOOGLE_CLIENT_ID"
$env:Authentication__Google__ClientSecret = "GOOGLE_CLIENT_SECRET"
$env:Frontend__BaseUrl = "http://localhost:5173"
dotnet run --project backend/src/FootballTrivia.Api
```

`GOOGLE_CLIENT_ID` və `GOOGLE_CLIENT_SECRET` nümunə adlarıdır; real dəyərləri Google Cloud Console-dan götürün. Onları `appsettings.json`, nümunə konfiqurasiyalar və ya source control-a yazmayın. Google hesabının e-poçtu təsdiqlənmiş olmalıdır; təsdiqlənmiş e-poçtla əvvəlcədən qeydiyyatdan keçmiş hesab Google girişinə təhlükəsiz bağlanır.

E-poçt hesablarında ASP.NET Core Identity istifadə olunur: ən azı 8 simvol, böyük/kiçik hərf, rəqəm və xüsusi simvol tələb edilir; ardıcıl uğursuz girişlər hesabı müvəqqəti kilidləyir. Brauzer cookie autentifikasiyası `HttpOnly`, `Secure`, `SameSite=None` parametrləri və dəyişən əməliyyatlar üçün antiforgery token ilə qurulub. API CORS siyahısında Vite origin-i (`http://localhost:5173`) olmalıdır.

## Dostluq API-si

- `GET /friends/users?q=` — e-poçt və ya görünən adla axtarır, amma e-poçtu cavabda açıqlamır.
- `GET /friends` — gələn/göndərilən sorğular və dostlar.
- `POST /friends/requests` — `{ "userId": "..." }` ilə sorğu göndərir.
- `POST /friends/requests/{id}/accept` və `/reject` — gələn sorğuya cavab verir.
- `DELETE /friends/requests/{id}` — göndərilmiş sorğunu ləğv edir.
- `DELETE /friends/{userId}` — dostluqdan çıxarır.

Bu endpoint-lər giriş tələb edir. İstifadəçi cütlüyü bazada normallaşdırılıb və unikal saxlanılır; özünə sorğu və təkrar aktiv sorğu/dostluq mümkün deyil.

Klubun əsas komanda olub-olmaması klub adındakı U15–U23, academy/youth/reserve, II/III/B/C və tanınmış ehtiyat komanda adlarından təxmin edilir. Bu filtr axtarış və oyun seçimində tətbiq edilir, amma klub, futbolçu və əlaqə sətirləri bazadan silinmir. Mənbə adlandırması hər yerdə eyni deyil; qeyri-adi adlar sonradan əl ilə nəzərdən keçirilə bilər.

## Oyun rejimləri

- **Klub cütü (Classic/Random5):** əvvəlki iki oyunçulu otaq axını saxlanılıb; hər iki rejim eyni ortaq futbolçu yoxlamasından istifadə edir.
- **Sağ qalma:** SignalR-də `StartSurvival(displayName, leagueMode, leagueId)` ilə başlayır. `SubmitSurvivalAnswer(answer, roundNumber)` cavabı yoxlayır. Düzgün cavab xal verir və təkrarlanmamış ortaq klub cütü seçir; səhv cavab oyunu bitirir. Daxil olmuş istifadəçinin ən yaxşı nəticəsi `HighScores`-da qalır. İlk 20 hesab nəticəsi `GET /games/leaderboard`-da görünür. Qonaq oynaya bilər, amma hesabına bağlı rekord yazılmır.
- **Futbolçunu tap:** `CreateRoom(..., gameMode: "GuessPlayer", ..., revealSeconds: 10)` ilə otaq yaradılır; ikinci oyunçu qoşulan kimi üç raund başlayır. `SubmitAnswer(answer, roundNumber)` eyni anda hər iki oyunçudan cavab qəbul edir. Səhv cavab raundu bitirmir və həmin oyunçuya iki saniyəlik fasilə verir. Tək oyunçu üçün SignalR metodları `StartGuessPlayerSolo`, `SubmitGuessPlayerSoloAnswer` və `GetGuessPlayerSoloState`-dır; tək oyunçu oyunu on raund davam edir. Nəticələr `GameResults`-da saxlanır.

`GuessPlayer`-da sistem təsadüfi futbolçu seçir və karyera klublarını köhnədən yeniyə hər `revealSeconds` saniyədən bir göstərir. İlk klub açılan kimi cavab qəbul edilir. Xal `max(1, 6 - açılmış klub sayı)` ilə hesablanır: bir klubdan sonra 5, iki klubdan sonra 4, üç klubdan sonra 3, dörd və daha çox klubdan sonra ən azı 1 xal. İli olmayan əlaqələr siyahının sonuna düşür, eyni klub təkrar göstərilmir. Ad uyğunlaşdırması böyük/kiçik hərfi və diakritik işarələri nəzərə almır, `PlayerAliases` və `SearchAliases`-ı da yoxlayır. Səhv cavab üçün hər oyunçuya bir saniyəlik fasilə verilir.

Yeni `20261110150000_SinglePlayerGameModes` migration-ı Development API başlayanda mövcud konfiqurasiyaya uyğun avtomatik tətbiq olunur. `HighScores` və `GameResults` cədvəlləri əlavə edilir; mövcud oyunçu, klub və karyera qeydləri dəyişdirilmir.

**Top 5 liqa:** kod canonical Transfermarkt liqa ID-lərini `GB1`, `ES1`, `IT1`, `L1`, `FR1` kimi tanıyır. `IsTopFive` işarələri dəqiq beş liqanı verməsə, həmin beş ID ehtiyat seçim kimi istifadə olunur. Seeder liqa adlarını/ID-lərini normallaşdırıb klublara bağlayır. Top 5 yenə işləməsə, əvvəlcə `Leagues` endpoint-in cavabında bu beş ID-nin olduğunu, sonra klublarda `LeagueId`-lərin düzgün bağlı olduğunu yoxlayın; CSV idxalından sonra API-ni yenidən başladın.

## Təhlükəsiz migration və liqa/klub məlumatlarının yenilənməsi

Yeni migration-lar klub liqa sıralamasını, əsas klub havuzunu və şəkil atribusiya sahələrini əlavə edir. Development API başlananda migration-ları avtomatik tətbiq edir. Mövcud bazanı dəyişməzdən əvvəl pgAdmin-də bazaya sağ klikləyib **Backup…** seçin, formatı **Custom** saxlayın və `.backup` faylını ayrıca qovluğa yazın. Backup tamamlandıqdan sonra:

Futbolçu axtarışında ləqəblər üçün `20261209103000_PlayerAliasSearchIndex` adlı GIN trigram indeksi də əlavə olunur. API ilk dəfə yenidən başlayanda bu indeks migration ilə qurulur.

```powershell
dotnet run --project backend/src/FootballTrivia.Seeder -- --clubs "data/raw/sptd/clubs.csv"
```

Bu, klubları və liqa əlaqələrini mövcud sətirləri silmədən yeniləyir, liqa adlarını/rank-larını normallaşdırır və Top klublar üçün sabit siyahını işarələyir. `data/raw/sptd/clubs.csv` faylı yoxdursa, öz `clubs.csv` faylının yolunu yazın. Sonra API-ni yenidən başladın. Yoxlama: `/leagues` cavabında `GB1`, `ES1`, `IT1`, `L1`, `FR1` liqalarının `seniorClubCount` dəyəri sıfırdan böyük, Top 5 liqaların `topClubCount`-u isə uyğun məlumat olduqda 6 olmalıdır. Karyera əlaqələri və oyunçu/klub sətirləri silinmir.

Oyunçu/klub şəkilləri hələ avtomatik mövcud olmur. Lisenziyalı Commons fayllarını lokal saxlamaq üçün migration-dan sonra Seeder-də `--images true --image-limit 100` verin; limit hər entity növü üçün maksimum saydır. Endirilən hər faylın mənbə/lisenziyası `wwwroot/images/attributions.jsonl`-da yazılır. Commons-da uyğun və icazə verilən lisenziyalı fayl tapılmayan qeydlər şəkilsiz qalır.

Transfermarkt snapshot-ından sonrakı təsdiqlənmiş karyera məlumatları `data/manual/player-club-overrides.csv` faylına mənbə URL-i ilə əlavə edilə bilər. Mövcud Transfermarkt transferlərini və bu əlavələri birlikdə, təkrarsız idxal etmək üçün kök qovluqdan:

```powershell
dotnet run --project backend/src/FootballTrivia.Seeder -- --transfers "data/raw/sptd/transfers.csv" --player-clubs "data/manual/player-club-overrides.csv"
```

Bu əməliyyat mövcud karyera sətirlərini silmir; eyni futbolçu/klub/illər əlaqəsi varsa təkrar əlavə etmir. `source_url` CSV-də mənbə qeydi kimi saxlanılır.
