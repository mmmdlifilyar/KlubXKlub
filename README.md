# Klub X Klub

Azərbaycan dilində futbol viktorinası. Oyunçular klub karyeraları və futbolçu bilikləri üzrə tək və dostları ilə yarışa bilər.

## Texnologiyalar

- **Frontend:** React, TypeScript, Vite, SignalR
- **Backend:** ASP.NET Core 8 Web API, Entity Framework Core, SignalR
- **Verilənlər bazası:** PostgreSQL

## Oyun rejimləri

- **Klub cütü:** iki klubda da çıxış etmiş futbolçunu ilk tapan raund xalını qazanır.
- **Sağ qalma:** tək oyunçu ardıcıl olaraq ortaq futbolçuları tapmağa çalışır.
- **Futbolçunu tap:** sistem futbolçu seçir, karyera klublarını açır; oyunçu futbolçunun adını təxmin edir.

## Lokal işə salmaq

### Tələblər

- .NET 8 SDK
- Node.js və npm
- İşlək PostgreSQL xidməti və layihə üçün yaradılmış verilənlər bazası

### 1. Backend

Kök qovluqda API üçün PostgreSQL bağlantısını User Secrets-də saxlayın (öz istifadəçi adı, parol və baza adınızla):

```powershell
dotnet user-secrets init --project backend/src/FootballTrivia.Api
dotnet user-secrets set "ConnectionStrings:FootballTrivia" "Host=localhost;Port=5432;Database=footballtrivia;Username=postgres;Password=YOUR_PASSWORD" --project backend/src/FootballTrivia.Api
dotnet run --project backend/src/FootballTrivia.Api
```

Development profilində Swagger: <https://localhost:58268/swagger>. Migration-lar API Development rejimində başladıqda tətbiq olunur. Məlumat bazası və ya bağlantı ayarları hazır deyilsə, əvvəl [backend quraşdırma qeydlərinə](backend/README.md) baxın.

### 2. Frontend

Yeni terminalda:

```powershell
cd frontend
npm install
npm run dev
```

Vite tətbiqi <http://localhost:5173> ünvanında açılır. API ünvanını dəyişmək lazım olarsa, `frontend/.env.example` faylını `frontend/.env.local` adı ilə köçürüb `VITE_API_BASE_URL` dəyərini yeniləyin.

## Məlumat bazasının doldurulması

Oyunçu, klub və karyera məlumatlarının xam dataset faylları repoya daxil edilməyib: onlar böyükdür və öz mənbə/lisenziya şərtləri var. CSV-ləri `data/raw/` qovluğuna yerləşdirmək və import etmək üçün [Seeder təlimatına](backend/src/FootballTrivia.Seeder/README.md) baxın. Seeder mövcud məlumatları qoruyaraq əlavə və yeniləmə aparır.

## Google OAuth

Google Client ID və Client Secret-i repoya yazmayın. OAuth qurulması və tələb olunan environment dəyişənləri `backend/README.md` faylında göstərilib. Google girişi yalnız bu dəyərlər API mühitində qurulduqda aktiv olur.

## Qovluqlar

```text
backend/    ASP.NET API, tətbiq qatları, Seeder və testlər
frontend/   React/Vite tətbiqi
data/       Kiçik əl ilə idarə olunan alias və override faylları
```
