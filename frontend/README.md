# Klub x Klub frontend

React, Vite, TypeScript və SignalR əsaslı iki oyunçulu futbol viktorinası.

## Başlatmaq

Əvvəl `FootballTrivia.Api` layihəsini işə salın. API-nin development profili Swagger-i `https://localhost:58268/swagger` ünvanında açır və Vite üçün `http://localhost:5173` CORS icazəsi verilib.

Frontend qovluğunda terminal açıb:

```powershell
npm install
npm run dev
```

Vite səhifəni `http://localhost:5173` ünvanında təqdim edir. İki oyunçu eyni otağa qoşulmaq üçün fərqli brauzer pəncərələrindən istifadə etsin; məsələn, biri adi, digəri gizli pəncərədə.

API ünvanını dəyişmək üçün `.env.example` faylını `.env.local` kimi köçürüb `VITE_API_BASE_URL` dəyərini yeniləyin. Frontend SignalR bağlantısı üçün `/hubs/game` yolunu, klub axtarışı üçün `GET /clubs?q=`, futbolçu axtarışı üçün `GET /players/search?q=` endpoint-lərini istifadə edir.

Hesab bölməsində e-poçt/şifrə ilə qeydiyyat və giriş, həmçinin dost axtarışı və dostluq sorğularının idarəsi var. Sorğu və giriş endpoint-ləri eyni mənşə yoxlaması ilə yanaşı antiforgery token istifadə edir. Google düyməsi yalnız API-də `Authentication__Google__ClientId` və `Authentication__Google__ClientSecret` qurulduqda aktivləşir. Tam quraşdırma addımları `backend/README.md` faylındadır.

## Oyun rejimləri

Ana səhifədə **Oyun rejimi** sahəsindən Klub cütü, Sağ qalma və ya Futbolçunu tap seçilir. Sağ qalma tək oyunçu rejimidir və nəticə cədvəlini göstərir. Futbolçunu tap rejimində tək oynamaq və ya otaq qurub dostla oynamaq mümkündür; klubların açılma intervalı 5–20 saniyə seçilir. Otaqlı oyun uzaqdakı iki brauzerdə işləyir.

## Oyun qaydaları

Otaq yaradan şəxs qalibiyyət həddini (3 və ya 5 xal), klub seçmə vaxtını və cavab raundunun vaxtını təyin edir. Klub seçmə sayğacı ikinci oyunçu qoşulanda başlayır. İki klub seçiləndən sonra hər iki oyunçu eyni vaxtda futbolçu axtarıb cavab göndərə bilər; serverin birinci düzgün cavab kimi qəbul etdiyi cavab 1 xal qazandırır. Düzgün cavabdan və ya cavab vaxtı bitəndən sonra xallar saxlanılır, amma növbəti raund üçün yeni klub cütlüyü seçilir. Eyni futbolçu oyun ərzində təkrar istifadə edilmir; oyunçu öz əvvəlki raundundakı klubu ardıcıl raundda seçə bilməz, amma arada başqa klub seçdikdən sonra ona qayıda bilər. İstifadə olunmamış ortaq futbolçusu olmayan klub cütlüyü rədd edilir. Klub seçimi vaxtında iki dəfə tamamlanmasa, otaq bağlanır. Aktiv oyunda oyunçu “Təslim ol” düyməsi ilə məğlubiyyəti qəbul edə bilər.
