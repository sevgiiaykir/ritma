# Ritma Backend ve Web Paneli Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Sağlayıcıların randevu ve müşterilerini yönettiği, danışanların linkten randevu aldığı bellek içi bir ASP.NET Core API'si ve onu kullanan saf HTML/CSS/JS web paneli.

**Architecture:** `backend/` altında üç katman var: `Ritma.Core` (modeller, kurallar, servisler, depo arayüzleri; ASP.NET bağımlılığı yok), `Ritma.Infrastructure` (bellek içi depolar, demo verisi) ve `Ritma.Api` (Minimal API, çerezle giriş, `web/` klasörünü statik sunma). `web/` altında tanıtım sayfası, panel (`app/`) ve rezervasyon sayfaları (`r/`) bulunur. Backend servisleri ve API, red-green-refactor yaklaşımıyla TDD ile yazılır.

**Tech Stack:** .NET 10 (SDK 10.0.401), ASP.NET Core Minimal API, xUnit, `Microsoft.AspNetCore.Mvc.Testing`; saf HTML/CSS/JS (panelde ES modülleri); başsız Edge ile tarayıcı testleri.

**Spec:** `docs/superpowers/specs/2026-11-29-backend-and-panel-design.md`

## Global Constraints

- Uygulama kodunda dış NuGet paketi kullanılmaz. Test projelerinde yalnızca `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `Microsoft.AspNetCore.Mvc.Testing` kullanılır. `Microsoft.Extensions.TimeProvider.Testing` gibi paketler **kullanılmaz**; sahte saat test projesinde elle yazılır.
- Web tarafında npm, `package.json`, derleme aracı ve çerçeve kullanılmaz.
- Dosya, klasör, sınıf ve uç nokta adları İngilizce olur. Kullanıcıya görünen bütün metinler (API `title` ve `errors` mesajları dahil) Türkçe olur.
- CSS sınıfları `bolum__parca` biçiminde yazılır. Yeni renkler `:root` değişkeni olarak eklenir. Sayfalar 360px genişlikte yatay taşmaz ve klavyeyle kullanılabilir.
- Saat dilimi: `Europe/Istanbul`. API saatleri `+03:00` ofsetli ISO 8601 biçiminde, tarihleri `YYYY-MM-DD` biçiminde alır ve döndürür.
- Kişisel veri (telefon, e-posta, doğum tarihi) log'a yazılmaz.
- Commit'ler `sevgiiaykir` kimliğiyle `feature/backend` dalına atılır. Kullanıcı her görevin sonunda commit atılmasına ve iş bitince PR açılmasına onay verdi. Force push, merge ve dal silme **yapılmaz**.
- Commit mesajlarının sonuna şu satır eklenir: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`
- Komutlar: `dotnet test backend/Ritma.sln` (tüm .NET testleri), `dotnet run --project backend/src/Ritma.Api` (sunucu).

## Review Focus

1. **Eşzamanlı rezervasyon:** Aynı saat için aynı anda gelen iki istekten (panel + link ya da iki link) yalnızca biri başarılı olmalı. Task 12'deki `ConcurrentBookings_OnlyOneSucceeds` testi bunu kontrol eder.
2. **Sağlayıcılar arası veri sızıntısı:** Başka bir sağlayıcının müşterisine ya da randevusuna yapılan her istek (okuma, düzenleme, durum değiştirme) 404 dönmeli. Task 10 ve 11'deki `OtherProviders*_Returns404` testleri bunu kontrol eder.
3. **Gün sınırı ve saat dilimi:** Sunucu UTC'de çalışsa bile "bugün" İstanbul saatine göre hesaplanmalı (ör. UTC 22:30 = İstanbul 01:30, ertesi gün). Task 6'daki `Calculate_UsesIstanbulDate_WhenUtcIsPreviousDay` ve Task 11'deki `Today_UsesIstanbulDate` testleri bunu kontrol eder.
4. **İptal edilen saatin yeniden açılması:** İptal edilen randevunun saati hem panelde (yeni randevu eklenebilmeli) hem rezervasyon linkinde (boş saatlerde görünmeli) tekrar kullanılabilmeli. Task 8'deki `Create_AllowsSlotOfCancelledAppointment` ve Task 12'deki `ClientCancel_ReopensSlot` testleri bunu kontrol eder.
5. **Hatalı ya da kötü niyetli girdi:** JSON olmayan gövde, eksik alan, `end <= start`, geçersiz telefon ve tahmin edilmeye çalışılan iptal anahtarı. Bunların hepsi 400 ya da 404 dönmeli, hiçbiri 500 dönmemeli. Task 9'daki `NonJsonBody_Returns415`, Task 11'deki `InvalidRange_Returns400` ve Task 12'deki `UnknownCancelToken_Returns404` testleri bunu kontrol eder.

---

### Task 1: Tanıtım sayfasını `web/` altına taşı ve ortak temayı ayır

**Files:**
- Move: `index.html`, `styles.css`, `signup-form.js` → `web/`. `tests/signup-form.test.html` → `web/tests/`
- Create: `web/shared/theme.css` (`:root` değişkenleri, `.button` ve odak stilleri)
- Modify: `web/styles.css` (`:root` ve `.button` kuralları buradan çıkarılır), `web/index.html` (`shared/theme.css` dosyası `styles.css`'ten önce bağlanır)

**Interfaces:**
- Produces: `web/shared/theme.css` dosyası. Tüm `:root` renk değişkenleri ve `.button`, `.button:hover:not(:disabled)`, `.button:disabled`, `.button:focus-visible` kuralları burada olur. Sonraki görevlerdeki bütün sayfalar bunu `<link rel="stylesheet" href="/shared/theme.css">` ile bağlar. Tanıtım sayfası ise diskten de açılabilsin diye göreli yolla bağlar: `shared/theme.css`.

- [ ] **Step 1:** `git mv` ile dosyaları taşı. `:root` bloğunu ve `.button` kurallarını `web/shared/theme.css` dosyasına aynen taşı.
- [ ] **Step 2: Doğrula.** `web/tests/signup-form.test.html` başsız Edge ile açılınca `8/8 geçti` yazmalı. `web/index.html` dosyasının 1280px ve 360px genişlikteki ekran görüntüleri taşımadan öncekiyle aynı olmalı: koyu tema, taşma yok.
- [ ] **Step 3: Commit:** `refactor: tanıtım sayfası web/ altına taşındı, ortak tema ayrıldı`

---

### Task 2: Backend iskeleti

**Files:**
- Create: `backend/Ritma.sln`, `backend/src/Ritma.Core/Ritma.Core.csproj`, `backend/src/Ritma.Infrastructure/Ritma.Infrastructure.csproj`, `backend/src/Ritma.Api/Ritma.Api.csproj` (+`Program.cs`, `appsettings.json`, `Properties/launchSettings.json`), `backend/tests/Ritma.Core.Tests/`, `backend/tests/Ritma.Api.Tests/`, `backend/.gitignore` (`bin/`, `obj/`)
- Test: `backend/tests/Ritma.Api.Tests/StaticFilesTests.cs`

**Interfaces:**
- Produces:
  - Proje referansları: Api → Core ve Infrastructure, Infrastructure → Core, Core.Tests → Core ve Infrastructure, Api.Tests → Api.
  - `Program.cs` dosyasının sonuna `public partial class Program;` eklenir, böylece `WebApplicationFactory<Program>` kullanılabilir.
  - Ayarlar: `Web:RootPath` (varsayılan `"../../../web"`, Api projesinin içerik köküne göre çözülür). `RateLimiting:PermitPerMinute` (varsayılan `10`).
  - `Ritma.Api.Tests/RitmaFactory.cs`: `WebApplicationFactory<Program>` sınıfından türer. Ortamı `"Testing"` yapar, `RateLimiting:PermitPerMinute` değerini `1000` yapar ve `TimeProvider` yerine `FakeTimeProvider` koyar. Sahte saatin başlangıcı `2026-12-01T09:00:00+03:00` (Salı).
  - `FakeTimeProvider` (her iki test projesinde de bulunur, Core.Tests'teki dosya Api.Tests'e bağlantı olarak eklenir): `TimeProvider` sınıfından türer. Üyeleri: `SetNow(DateTimeOffset)`, `Advance(TimeSpan)`, `override GetUtcNow()`, `override LocalTimeZone => UTC`.
- Static dosya kuralları (`Program.cs`):
  - `/` adresi `web/index.html`'i sunar.
  - `/app/` adresi `web/app/index.html`'i sunar.
  - `/r/{slug}` → `web/r/index.html`. `/r/iptal/{token}` → `web/r/cancel.html`. İkisi de `MapFallbackToFile` benzeri bir yönlendirmeyle yapılır ve `/api` ile başlamayan yollar için geçerlidir.

- [ ] **Step 1: Failing test:** `Root_ServesLandingPage`. `GET /` 200 dönmeli ve gövde `<h1 class="hero__title">Ritma</h1>` içermeli. `GET /shared/theme.css` 200 dönmeli.
- [ ] **Step 2:** `dotnet test backend/Ritma.sln` → FAIL (proje ya da uç nokta yok).
- [ ] **Step 3:** Projeleri oluştur, `Program.cs` içinde `UseDefaultFiles` ve `UseStaticFiles` ayarlarını `Web:RootPath` yoluyla `PhysicalFileProvider` üzerinden yap.
- [ ] **Step 4:** `dotnet test backend/Ritma.sln` → PASS.
- [ ] **Step 5: Commit:** `feat(backend): çözüm iskeleti ve web/ statik sunumu`

---

### Task 3: Telefon normalizasyonu (Core)

**Files:** Create `backend/src/Ritma.Core/Text/PhoneNumber.cs`. Test: `backend/tests/Ritma.Core.Tests/PhoneNumberTests.cs`

**Interfaces:**
- Produces:
  - `public static bool PhoneNumber.TryNormalize(string? input, out string normalized)`
  - `public static string PhoneNumber.DigitsOnly(string? input)`

- [ ] **Step 1: Failing tests (`[Theory]`):**
  - `"5321234567"`, `"05321234567"`, `"905321234567"`, `"+90 532 123 45 67"` ve `"(0532) 123-4567"` → `true` ve `"+905321234567"`.
  - `null`, `""`, `"532123456"` (9 hane), `"04321234567"` (5 ile başlamıyor), `"123"` ve `"9053212345678"` → `false`.
- [ ] **Step 2:** Run → FAIL. **Step 3:** Implement. **Step 4:** Run → PASS.
- [ ] **Step 5: Commit:** `feat(core): telefon normalizasyonu`

---

### Task 4: Türkçe metin sadeleştirme ve slug (Core)

**Files:** Create `backend/src/Ritma.Core/Text/TextFolding.cs`, `backend/src/Ritma.Core/Text/SlugGenerator.cs`. Test: `TextFoldingTests.cs`, `SlugGeneratorTests.cs`

**Interfaces:**
- Produces:
  - `public static string TextFolding.Fold(string? s)`: Küçük harfe çevirir ve `ı/İ→i`, `ş→s`, `ğ→g`, `ü→u`, `ö→o`, `ç→c` dönüşümlerini yapar, baştaki ve sondaki boşlukları atar. `null` için `""` döner.
  - `public static string SlugGenerator.FromName(string name)`
  - `public static string SlugGenerator.MakeUnique(string baseSlug, Func<string, bool> exists)`

- [ ] **Step 1: Failing tests:**
  - `Fold("  ŞİRİN Çağlar ") == "sirin caglar"`, `Fold("IŞIK") == "isik"`.
  - `FromName("Ayşe Yılmaz") == "ayse-yilmaz"`, `FromName("  Dr. Öykü  Ünal! ") == "dr-oyku-unal"`.
  - `FromName("!!!") == "danisman"`. Boş sonuç çıktığında yedek değer kullanılır.
  - `MakeUnique("ayse", s => s is "ayse" or "ayse-2") == "ayse-3"`, `MakeUnique("ali", _ => false) == "ali"`.
- [ ] **Steps 2–4:** RED → GREEN.
- [ ] **Step 5: Commit:** `feat(core): Türkçe metin sadeleştirme ve slug üretimi`

---

### Task 5: Modeller ve randevu kuralları (Core)

**Files:** Create `backend/src/Ritma.Core/Model/*.cs`, `backend/src/Ritma.Core/Scheduling/AppointmentRules.cs`, `backend/src/Ritma.Core/RitmaTime.cs`. Test: `AppointmentRulesTests.cs`

**Interfaces:**
- Produces (Model):
  - `enum Gender { Female, Male, Unspecified }`
  - `enum AppointmentStatus { Scheduled, Attended, NoShow, Cancelled }`
  - `enum AppointmentSource { Panel, BookingLink }`
  - `enum CancelledBy { Provider, Client }`
  - `record TimeRange(TimeOnly Start, TimeOnly End)`
  - `sealed class WorkingHours`: `IReadOnlyDictionary<DayOfWeek, TimeRange?> Days`. Ayrıca `static WorkingHours Default` (Pazartesi–Cuma 09:00–17:00, hafta sonu `null`) ve `TimeRange? For(DayOfWeek)`.
  - `sealed class Provider { Guid Id; string Email; string DisplayName; string PasswordHash; string Slug; int SessionLengthMinutes = 50; WorkingHours WorkingHours; DateTimeOffset CreatedAt; }`
  - `sealed class Client { Guid Id; Guid ProviderId; string FullName; string Phone; string? Email; DateOnly? BirthDate; Gender? Gender; DateTimeOffset CreatedAt; bool IsIncomplete => BirthDate is null || Gender is null; }`
  - `sealed class Appointment { Guid Id; Guid ProviderId; Guid ClientId; DateTimeOffset Start; DateTimeOffset End; AppointmentStatus Status; AppointmentSource Source; string CancelToken; DateTimeOffset? CancelledAt; CancelledBy? CancelledBy; DateTimeOffset CreatedAt; }`
  - Sınıfların özellikleri `{ get; set; }` olur. Depolar kopya döndürmez; bellek içi depolarda nesneler kilit altında değiştirilir (Task 7).
- Produces (Kurallar):
  - `static TimeZoneInfo RitmaTime.Zone`: `TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")`
  - `static DateTimeOffset RitmaTime.ToLocal(DateTimeOffset)`
  - `static DateOnly RitmaTime.Today(TimeProvider)`
  - `static DateTimeOffset RitmaTime.At(DateOnly, TimeOnly)`
  - `static bool AppointmentRules.Overlaps(DateTimeOffset aStart, DateTimeOffset aEnd, DateTimeOffset bStart, DateTimeOffset bEnd)`: `aStart < bEnd && aEnd > bStart`
  - `static string? AppointmentRules.ValidateRange(DateTimeOffset start, DateTimeOffset end)`: Kural bozulmuşsa Türkçe mesaj, değilse `null` döner. Mesajlar:
    - `end <= start` → `"Bitiş saati başlangıçtan sonra olmalı."`
    - Yerel tarihler farklı → `"Randevu aynı gün içinde başlayıp bitmeli."`
    - `< 5 dk` → `"Randevu en az 5 dakika olmalı."`
    - `> 8 sa` → `"Randevu en fazla 8 saat olabilir."`
  - `static bool AppointmentRules.CanTransition(AppointmentStatus from, AppointmentStatus to, DateTimeOffset start, DateTimeOffset now)`
  - `static bool AppointmentRules.CanEdit(AppointmentStatus s) => s == Scheduled`
  - `static bool AppointmentRules.BlocksTime(AppointmentStatus s) => s != Cancelled`

- [ ] **Step 1: Failing tests:**
  - `Overlaps`:
    - 10:00–11:00 ile 10:30–11:30 → `true`.
    - 10:00–11:00 ile 11:00–12:00 → `false` (art arda).
    - 10:00–11:00 ile 09:00–12:00 → `true` (içeren).
  - `ValidateRange`: Dört hata mesajının her biri ve geçerli bir 10:00–10:50 aralığı → `null`. Gece yarısını geçen 23:30 → 00:30 aralığı → "aynı gün" mesajı.
  - `CanTransition`:
    - Scheduled → Attended: geçmişte `true`, gelecekte `false`.
    - Scheduled → Cancelled: gelecekte `true`.
    - Attended ↔ NoShow: `true`.
    - Cancelled → herhangi biri: `false`.
    - Attended → Scheduled: `false`.
  - `CanEdit`: yalnızca Scheduled için `true`.
  - `RitmaTime.Today`: `FakeTimeProvider` `2026-11-30T22:30:00Z` iken `2026-12-01`.
- [ ] **Steps 2–4:** RED → GREEN.
- [ ] **Step 5: Commit:** `feat(core): modeller ve randevu kuralları`

---

### Task 6: Boş saat hesabı (Core)

**Files:** Create `backend/src/Ritma.Core/Scheduling/SlotCalculator.cs`. Test: `SlotCalculatorTests.cs`

**Interfaces:**
- Produces:
  - `record DaySlots(DateOnly Date, IReadOnlyList<DateTimeOffset> Starts)`
  - `static IReadOnlyList<DaySlots> SlotCalculator.Calculate(WorkingHours hours, int sessionMinutes, IEnumerable<(DateTimeOffset Start, DateTimeOffset End)> busy, DateTimeOffset now, int days = 14, int minLeadMinutes = 60)`
  - Bugün de dahil olmak üzere `days` kadar gün döner. Kapalı günler de boş `Starts` listesiyle listeye girer. Aralığa sığmayan son parça atılır. `busy` listesine yalnızca iptal edilmemiş randevular verilir; bu süzmeyi çağıran taraf yapar.

- [ ] **Step 1: Failing tests** (`now` = Salı 2026-12-01 09:00 +03:00, saatler 09:00–17:00, seans 50 dk):
  - `Calculate_SplitsWorkingDay`:
    - 2026-12-02 için başlangıçlar 09:00, 09:50, …, 15:40 (toplam 9). 16:30 dahil değildir, çünkü 17:20'de biterdi.
  - `Calculate_ExcludesWithinLeadTime`:
    - Bugün 09:00 ve 09:50 hariç tutulur (60 dk kuralı). İlk başlangıç 10:40 olur.
  - `Calculate_ExcludesBusy`:
    - 2026-12-02 10:00–10:30 dolu. 09:50 (çakışıyor) çıkar. 09:00 ve 10:40 kalır.
  - `Calculate_ClosedDayHasNoSlots`:
    - 2026-12-05 (Cumartesi) için `Starts` boş.
  - `Calculate_Returns14Days`:
    - `Count == 14`, ilk gün 2026-12-01, son gün 2026-12-14.
  - `Calculate_UsesIstanbulDate_WhenUtcIsPreviousDay`:
    - `now = 2026-11-30T22:30:00Z` → ilk gün `2026-12-01`.
- [ ] **Steps 2–4:** RED → GREEN.
- [ ] **Step 5: Commit:** `feat(core): boş saat hesabı`

---

### Task 7: Depo arayüzleri ve bellek içi depolar

**Files:**
- Create: `backend/src/Ritma.Core/Data/IProviderStore.cs`, `IClientStore.cs`, `IAppointmentStore.cs`, `IProviderLock.cs`, `IPasswordHasher.cs`
- Create: `backend/src/Ritma.Infrastructure/InMemory/*.cs`
- Test: `backend/tests/Ritma.Core.Tests/InMemoryStoreTests.cs`

**Interfaces:**
- Produces (tümü `Task` döndürür):
  - `IProviderStore`:
    - `AddAsync(Provider)`
    - `FindByIdAsync(Guid)`
    - `FindByEmailAsync(string)`: büyük-küçük harf duyarsız
    - `FindBySlugAsync(string)`
    - `SlugExistsAsync(string)`
    - `UpdateAsync(Provider)`
  - `IClientStore`:
    - `AddAsync(Client)`
    - `FindAsync(Guid providerId, Guid id)`: başka sağlayıcıya aitse `null`
    - `FindByPhoneAsync(Guid providerId, string normalizedPhone)`
    - `SearchAsync(Guid providerId, string? query, int limit)`: `TextFolding.Fold` ile ad içinde ya da `PhoneNumber.DigitsOnly` ile telefon içinde arar, ada göre sıralar.
    - `UpdateAsync(Client)`
  - `IAppointmentStore`:
    - `AddAsync(Appointment)`
    - `FindAsync(Guid providerId, Guid id)`
    - `FindByCancelTokenAsync(string token)`
    - `ListAsync(Guid providerId, DateTimeOffset from, DateTimeOffset toExclusive)`: `Start` alanına göre sıralı
    - `ListByClientAsync(Guid providerId, Guid clientId)`
    - `UpdateAsync(Appointment)`
  - `IProviderLock`: `Task<IDisposable> AcquireAsync(Guid providerId)`. Sağlayıcı başına bir `SemaphoreSlim(1,1)` kullanır.
  - `IPasswordHasher`: `string Hash(string password)` ve `bool Verify(string hash, string password)`. Uygulaması Task 9'da Api katmanında yazılır.
  - Infrastructure:
    - `InMemoryProviderStore`, `InMemoryClientStore`, `InMemoryAppointmentStore`: `ConcurrentDictionary` kullanır.
    - `InMemoryProviderLock`
    - `static IServiceCollection AddRitmaInMemory(this IServiceCollection)`

- [ ] **Step 1: Failing tests:**
  - `ClientSearch_FoldsTurkishAndMatchesPhoneDigits`:
    - "Şule Çelik" `"sule"` ile bulunur. `+905321234567` `"532 123"` ile bulunur.
    - Başka bir sağlayıcının müşterisi dönmez.
  - `ClientFind_OtherProvider_ReturnsNull`
  - `ProviderFindByEmail_IsCaseInsensitive`
  - `AppointmentList_FiltersByRangeAndProvider_SortedByStart`
  - `ProviderLock_SerializesSameProvider`: İkinci `AcquireAsync`, birincisi `Dispose` edilene kadar tamamlanmaz. Farklı sağlayıcının kilidi beklemez.
- [ ] **Steps 2–4:** RED → GREEN.
- [ ] **Step 5: Commit:** `feat: depo arayüzleri ve bellek içi depolar`

---

### Task 8: Servisler (Core)

**Files:**
- Create: `backend/src/Ritma.Core/Services/Result.cs`, `ProviderService.cs`, `ClientService.cs`, `AppointmentService.cs`, `BookingService.cs`
- Test: `backend/tests/Ritma.Core.Tests/Services/*Tests.cs`

**Interfaces:**
- Produces:
  - `enum ErrorKind { Validation, NotFound, Conflict, Unauthorized }`
  - `sealed record Error(ErrorKind Kind, string Title, IReadOnlyDictionary<string, string>? Fields = null, object? Detail = null)`
  - `sealed record Result<T>(T? Value, Error? Error) { bool IsSuccess; static Result<T> Ok(T); static Result<T> Fail(Error); }`
  - **ProviderService**`(IProviderStore, IPasswordHasher, TimeProvider)`:
    - `Task<Result<Provider>> RegisterAsync(string email, string password, string displayName)`:
      - E-posta biçim hatası → Validation, alan `email`.
      - Parola < 8 → Validation, alan `password`, mesaj `"Parola en az 8 karakter olmalı."`
      - Ad boş → Validation, alan `displayName`.
      - Kayıtlı e-posta → Conflict, `"Bu e-posta ile kayıtlı bir hesap var."`
    - `Task<Result<Provider>> LoginAsync(string email, string password)`: Hata → Unauthorized, `"E-posta veya parola hatalı."`
    - `Task<Result<Provider>> UpdateSettingsAsync(Guid providerId, int sessionLengthMinutes, WorkingHours hours)`:
      - Seans süresi 10–240 aralığında değilse → Validation, alan `sessionLengthMinutes`.
      - `Start >= End` olan bir gün → Validation, alan `workingHours`.
  - **ClientService**`(IClientStore, IAppointmentStore, TimeProvider)`:
    - `CreateAsync(Guid providerId, string fullName, DateOnly? birthDate, Gender? gender, string phone, string? email)`:
      - Panel için ad, doğum tarihi, cinsiyet ve telefon zorunlu. Eksik ya da geçersiz alan → Validation, alan adıyla.
      - Gelecekteki doğum tarihi → Validation.
      - Telefon kayıtlıysa → Conflict, `"Bu telefonla kayıtlı bir müşteri var."`, `Detail = new { existingClientId }`.
    - `UpdateAsync(Guid providerId, Guid id, ...aynı alanlar)`:
      - Aynı kurallar geçerli. Telefon başka bir müşteriye aitse Conflict.
      - Linkten gelen bir müşteri güncellenirken doğum tarihi ve cinsiyet de zorunludur.
    - `SearchAsync(Guid providerId, string? query)`: en çok 50 sonuç.
    - `GetWithAppointmentsAsync(Guid providerId, Guid id)` → `Result<(Client, IReadOnlyList<Appointment>)>`
  - **AppointmentService**`(IAppointmentStore, IClientStore, IProviderLock, TimeProvider)`:
    - `CreateAsync(Guid providerId, Guid clientId, DateTimeOffset start, DateTimeOffset end)`:
      - Müşteri yok → NotFound.
      - `ValidateRange` hatası → Validation, alan `end`.
      - Kilit altında çakışma kontrolü yapılır. Çakışma → Conflict, `"Bu saatte başka bir randevu var."`, `Detail = new { start, end, clientName }`.
      - `CancelToken`: `RandomNumberGenerator` ile 32 bayt, base64url biçiminde.
    - `UpdateAsync(Guid providerId, Guid id, Guid clientId, DateTimeOffset start, DateTimeOffset end)`:
      - `!CanEdit` → Conflict, `"Bu randevu artık düzenlenemiyor."`
      - Çakışma kontrolünde randevunun kendisi hariç tutulur.
    - `ChangeStatusAsync(Guid providerId, Guid id, AppointmentStatus to)`:
      - `!CanTransition` → Conflict, `"Bu durum değişikliği yapılamaz."`
      - İptalde `CancelledAt = now` ve `CancelledBy = Provider` atanır.
    - `ListAsync(Guid providerId, DateOnly from, DateOnly to)`: İstanbul günleri, iki uç dahil. `from > to` ya da 62 günden uzun aralık → Validation.
  - **BookingService**`(IProviderStore, IClientStore, IAppointmentStore, IProviderLock, TimeProvider)`:
    - `GetSlotsAsync(string slug)` → `Result<IReadOnlyList<DaySlots>>`
    - `BookAsync(string slug, DateTimeOffset start, string fullName, string phone, string email)`:
      - Ad, telefon ve e-posta doğrulanır.
      - Kilit altında boş saatler yeniden hesaplanır. `start` listede yoksa → Conflict, `"Bu saat az önce doldu, lütfen başka bir saat seçin."`
      - Müşteri telefonla eşleştirilir. Eşleşen müşterinin adı değişmez; e-postası boşsa linkten gelen e-posta yazılır.
      - `End = start + sessionLength`, `Source = BookingLink`.
      - Dönüş: `Result<Appointment>`
    - `GetBookingAsync(string token)` → `Result<(Appointment, Provider)>`. Bilinmeyen anahtar → NotFound.
    - `CancelByClientAsync(string token)`: `Scheduled` değilse ya da başlangıç geçmişse → Conflict, `"Bu randevu artık iptal edilemiyor."`. İptalde `CancelledBy = Client` atanır.

- [ ] **Step 1: Failing tests** (her biri ayrı bir RED→GREEN döngüsü; FakeTimeProvider ve gerçek bellek içi depolarla, sahte depo yok):
  - Provider:
    - `Register_RejectsShortPassword`
    - `Register_RejectsDuplicateEmailCaseInsensitive`
    - `Register_GeneratesUniqueSlug`: iki "Ayşe Yılmaz" → `ayse-yilmaz` ve `ayse-yilmaz-2`
    - `Login_WrongPassword_Unauthorized`
    - `UpdateSettings_RejectsInvertedDay`
  - Client:
    - `Create_RequiresBirthDateAndGender`
    - `Create_NormalizesPhone`
    - `Create_DuplicatePhone_ConflictWithExistingId`
    - `Update_LinkClientRequiresBirthDateAndGender`
  - Appointment:
    - `Create_Conflict_ReturnsConflictDetail`
    - `Create_BackToBack_Allowed`
    - `Create_AllowsSlotOfCancelledAppointment`
    - `Create_InvalidRange_Validation`
    - `Update_ExcludesSelfFromConflict`
    - `Update_NonScheduled_Conflict`
    - `ChangeStatus_AttendedInFuture_Conflict`
    - `ChangeStatus_Cancel_SetsCancelledBy`
    - `List_UsesIstanbulDays`
    - `CancelToken_IsUniqueAnd43Chars`: 32 bayt base64url = 43 karakter.
  - Booking:
    - `Book_MatchesExistingClientByPhone_KeepsName_FillsEmptyEmail`
    - `Book_CreatesIncompleteClient`
    - `Book_TakenSlot_Conflict`
    - `Book_UnknownSlug_NotFound`
    - `CancelByClient_PastAppointment_Conflict`
    - `CancelByClient_ReopensSlotInGetSlots`
- [ ] **Step 2:** Her testi tek tek yaz, FAIL olduğunu gör, uygula, PASS olduğunu gör. Gerekirse yeniden düzenle (refactor). Her alt servis tamamlandığında `dotnet test backend/Ritma.sln` tamamen geçmeli.
- [ ] **Step 3: Commit'ler:** Her servis için bir commit:
  - `feat(core): ProviderService`
  - `feat(core): ClientService`
  - `feat(core): AppointmentService`
  - `feat(core): BookingService`

---

### Task 9: API giriş katmanı

**Files:**
- Create: `backend/src/Ritma.Api/Auth/AspNetPasswordHasher.cs`, `Auth/CurrentProvider.cs`, `Features/AuthEndpoints.cs`, `Http/JsonOnlyFilter.cs`, `Http/ResultExtensions.cs`
- Modify: `Program.cs`
- Test: `backend/tests/Ritma.Api.Tests/AuthTests.cs`, `backend/tests/Ritma.Api.Tests/TestClient.cs`

**Interfaces:**
- Produces:
  - `AspNetPasswordHasher : IPasswordHasher`: `Microsoft.AspNetCore.Identity.PasswordHasher<object>` sınıfını sarar. Bu sınıf ASP.NET Core paylaşılan çatısının parçasıdır, dış paket gerekmez.
  - Çerez ayarları:
    - Ad `ritma.auth`, `HttpOnly`, `SameSite=Lax`, `SecurePolicy=SameAsRequest`, 7 gün, kayan süre.
    - `Events.OnRedirectToLogin` ve `OnRedirectToAccessDenied`, yönlendirmek yerine 401 ve 403 döner.
  - Claim: `ClaimTypes.NameIdentifier` = sağlayıcının Id'si. `static Guid CurrentProvider.Id(ClaimsPrincipal)`.
  - `IResult ResultExtensions.ToHttp<T>(this Result<T>, Func<T, object> map)`: Hataları ProblemDetails'e çevirir:
    - Validation → 400 ve `errors`
    - NotFound → 404 (`title` "Kayıt bulunamadı.")
    - Conflict → 409 (`detail` alanı `Detail` nesnesini JSON olarak taşır)
    - Unauthorized → 401
  - `JsonOnlyFilter`: Bir endpoint filtresi. `POST` ve `PUT` isteklerinde `Content-Type` `application/json` değilse 415 döner (`title` "İstek JSON olmalı."). Bütün `/api` grubuna uygulanır.
  - İstek sınırlama politikası `"strict"`: IP başına sabit pencere, `RateLimiting:PermitPerMinute`, 429 ve `title` "Çok fazla deneme yaptınız, lütfen biraz bekleyin."
  - Uç noktalar `POST /api/auth/register|login|logout` ve `GET /api/auth/me`. Yanıt ve gövdeler spec'teki gibidir. `register` ve `login` uç noktalarında `"strict"` politikası uygulanır.
  - `TestClient` yardımcı metotları:
    - `Task<HttpClient> RegisterAsync(RitmaFactory f, string email = "a@test.tr", string name = "Ayşe Yılmaz")`: Çerezli bir istemci döner, `AllowAutoRedirect=false`.
    - `PostJsonAsync` / `PutJsonAsync`

- [ ] **Step 1: Failing tests:**
  - `Register_SetsCookie_AndMeReturnsProfile`: `me.slug == "ayse-yilmaz"`
  - `Register_DuplicateEmail_Returns409`
  - `Login_WrongPassword_Returns401WithTurkishTitle`
  - `Logout_ThenMe_Returns401`
  - `Me_WithoutCookie_Returns401NotRedirect`: Status 401 olmalı, `Location` başlığı olmamalı.
  - `NonJsonBody_Returns415`: `POST /api/auth/login`, `text/plain` gövdeyle.
  - `RateLimit_11thLogin_Returns429`: Bu test kendi factory'sinde `PermitPerMinute=10` kullanır.
- [ ] **Steps 2–4:** RED → GREEN.
- [ ] **Step 5: Commit:** `feat(api): kayıt, giriş, çıkış ve güvenlik katmanı`

---

### Task 10: API ayarlar ve müşteriler

**Files:** Create `backend/src/Ritma.Api/Features/SettingsEndpoints.cs`, `Features/ClientEndpoints.cs`, `Contracts/*.cs` (istek ve yanıt kayıtları). Test: `SettingsTests.cs`, `ClientTests.cs`

**Interfaces:**
- Produces (JSON alanları camelCase, enum'lar string olarak döner):
  - `GET|PUT /api/settings`
    - `workingHours` biçimi: `{ "monday": {"start":"09:00","end":"17:00"} | null, ... "sunday": ... }`
    - `bookingUrl` = `{scheme}://{host}/r/{slug}`
  - `GET /api/clients?query=` → `[{id, fullName, phone, email, birthDate, gender, isIncomplete}]`
  - `POST /api/clients`, `PUT /api/clients/{id}`
  - `GET /api/clients/{id}` → `{client, appointments:[{id,start,end,status}]}`
- Bütün grup `RequireAuthorization()` ile korunur.

- [ ] **Step 1: Failing tests:**
  - `Settings_DefaultsAndUpdate`: Varsayılan seans 50, Pazartesi 09:00–17:00, Cumartesi `null`. PUT sonrası GET yeni değerleri döner.
  - `Settings_InvalidSession_Returns400WithField`
  - `Clients_CreateSearchGet`
  - `Clients_DuplicatePhone_Returns409WithExistingId`
  - `Clients_InvalidPhone_Returns400Turkish`
  - `OtherProvidersClient_Returns404`: Hem GET hem PUT için.
  - `Clients_RequireAuth_401`
- [ ] **Steps 2–4:** RED → GREEN.
- [ ] **Step 5: Commit:** `feat(api): ayarlar ve müşteri uç noktaları`

---

### Task 11: API randevular

**Files:** Create `backend/src/Ritma.Api/Features/AppointmentEndpoints.cs`. Test: `AppointmentTests.cs`

**Interfaces:**
- Produces:
  - `GET /api/appointments?from=YYYY-MM-DD&to=YYYY-MM-DD` → `[{id, clientId, clientName, start, end, status, source}]`. Eksik ya da hatalı tarih → 400.
  - `POST /api/appointments`, `PUT /api/appointments/{id}`: `{clientId, start, end}`
  - `POST /api/appointments/{id}/status`: `{status}`, enum adı string olarak (`"Attended"` vb.)

- [ ] **Step 1: Failing tests:**
  - `Create_ThenListToday`
  - `Create_Overlap_Returns409WithConflictDetail`: `detail` içinde `clientName` bulunur.
  - `InvalidRange_Returns400`
  - `Update_Cancelled_Returns409`
  - `Status_AttendedFuture_Returns409`
  - `Status_CancelFreesTime`: İptalden sonra aynı saate yeni randevu 201 döner.
  - `OtherProvidersAppointment_Returns404`: GET listesinde görünmez; PUT ve status için 404.
  - `Today_UsesIstanbulDate`: Saat `2026-11-30T22:30Z`. `from=to=2026-12-01` sorgusu o günün randevusunu döndürür.
- [ ] **Steps 2–4:** RED → GREEN.
- [ ] **Step 5: Commit:** `feat(api): randevu uç noktaları`

---

### Task 12: API herkese açık rezervasyon

**Files:** Create `backend/src/Ritma.Api/Features/PublicEndpoints.cs`. Test: `PublicBookingTests.cs`

**Interfaces:**
- Produces:
  - Spec'teki 5 uç nokta.
  - `POST .../bookings` uç noktasında `"strict"` politikası uygulanır.
  - Yanıt: `{start, end, cancelUrl}`. `cancelUrl` = `{scheme}://{host}/r/iptal/{token}`
  - `GET /api/public/bookings/{token}` → `{providerName, start, end, status, canCancel}`

- [ ] **Step 1: Failing tests:**
  - `Slots_Returns14Days_WithoutBusy`
  - `Book_ThenSlotDisappears_AndAppearsInProviderList`: `source == "BookingLink"`
  - `Book_SamePhone_LinksExistingClient`
  - `Book_TakenSlot_Returns409Turkish`
  - `ConcurrentBookings_OnlyOneSucceeds`:
    - 10 paralel istek aynı `start` değerine gönderilir.
    - Tam 1 tanesi 200, kalan 9'u 409 döner.
    - Sonunda listede o saatte tek bir randevu bulunur.
  - `ClientCancel_ReopensSlot`
  - `ClientCancel_Twice_Returns409`
  - `UnknownCancelToken_Returns404`
  - `UnknownSlug_Returns404`
- [ ] **Steps 2–4:** RED → GREEN.
- [ ] **Step 5: Commit:** `feat(api): herkese açık rezervasyon ve iptal`

---

### Task 13: Demo verisi, sayfa yönlendirmeleri ve istek dosyası

**Files:** Create `backend/src/Ritma.Infrastructure/DemoSeeder.cs`, `backend/Ritma.http`. Modify `Program.cs`. Test: `DemoSeedTests.cs`, `StaticFilesTests.cs`

**Interfaces:**
- Produces:
  - `static Task DemoSeeder.SeedAsync(IServiceProvider sp)`
  - Yalnızca `IsDevelopment()` olduğunda `Program.cs` içinden çağrılır.
  - İçerik: `demo@ritma.local` / `demo1234`, ad "Demo Danışman", 8 müşteri, bugüne göre −3…+13 gün aralığında yaklaşık 15 randevu.
    - Geçmiştekilerin bir kısmı Attended, en az 1'i NoShow.
    - 1 tanesi Cancelled.
    - Bugün en az 3 randevu.

- [ ] **Step 1: Failing tests:**
  - `Seed_InDevelopment_DemoLoginWorks_TodayHas3Plus`: Development ortamlı bir factory ile.
  - `Seed_NotInTesting`: Testing ortamında demo e-postasıyla giriş 401 döner.
  - `AppRoute_ServesPanel`: `GET /app/` → 200 ve `web/app/index.html`. Bu görevde geçici bir yer tutucu sayfa yeterli, asıl panel Task 15'te.
  - `BookingRoute_ServesBookingPage`: `GET /r/ayse-yilmaz` → 200 ve `web/r/index.html`.
  - `CancelRoute_ServesCancelPage`
  - `UnknownApi_Returns404Json`: `/api/yok`, HTML'e yönlendirilmez.
- [ ] **Steps 2–4:** RED → GREEN. `Ritma.http` dosyasına kayıt → giriş → müşteri → randevu → slots → booking → cancel sırasıyla örnek istekler ekle.
- [ ] **Step 5:** `dotnet run --project backend/src/Ritma.Api` çalıştır, `Ritma.http`'deki istekleri `curl` ile sırayla dene. Beklenen sonuçlar: 200/201/409.
- [ ] **Step 6: Commit:** `feat: demo verisi, sayfa yönlendirmeleri ve örnek istekler`

---

### Task 14: Web ortak JS yardımcıları

**Files:**
- Create: `web/shared/api.js`, `web/shared/dates.js`, `web/shared/format.js`, `web/shared/ui.css`
- Test: `web/tests/shared.test.html`. Bu sayfa `/tests/shared.test.html` adresinden sunucu üzerinden açılır, çünkü ES modülleri `file://` üzerinden yüklenmez.

**Interfaces:**
- Produces (ES modülleri):
  - `api.js`:
    - `apiGet(path)`, `apiPost(path, body = {})`, `apiPut(path, body)`: Her zaman JSON gönderir.
    - 401 dönerse `/app/login.html` adresine yönlendirir. Bu davranış `{ redirectOn401: false }` seçeneğiyle kapatılabilir.
    - Hata durumunda `ApiError { status, title, errors, detail }` fırlatır.
  - `dates.js`:
    - `toIsoDate(Date)`
    - `toApiDateTime(dateStr, timeStr)` → `"YYYY-MM-DDTHH:mm:00+03:00"`
    - `startOfWeek(dateStr)`: Pazartesi
    - `monthGrid(year, month)`: Pazartesi başlangıçlı 6×7 tarih dizisi
    - `addDays(dateStr, n)`
  - `format.js`:
    - `formatTimeRange(startIso, endIso)` → `"10:00–10:50"`
    - `formatDayTitle(dateStr)` → `"1 Aralık 2026, Salı"`
    - `statusLabel(status)` → `"Planlandı" | "Geldi" | "Gelmedi" | "İptal"`
    - `genderLabel(g)`
    - `formatPhone("+905321234567")` → `"0532 123 45 67"`
  - `ui.css`: Panel ve rezervasyon sayfalarının ortak bileşenleri: form alanı, sekme, iletişim kutusu (`<dialog>`), durum etiketi. Tümü `theme.css` değişkenleriyle yazılır.

- [ ] **Step 1: Failing tests (shared.test.html):**
  - `monthGrid(2026, 12)[0] == "2026-11-30"` ve uzunluğu 42.
  - `startOfWeek("2026-12-03") == "2026-11-30"`
  - `toApiDateTime("2026-12-01","09:05") == "2026-12-01T09:05:00+03:00"`
  - `formatTimeRange("2026-12-01T10:00:00+03:00","2026-12-01T10:50:00+03:00") == "10:00–10:50"`. Bu sonuç tarayıcının kendi saat diliminden bağımsız olmalı.
  - `formatDayTitle("2026-12-01") == "1 Aralık 2026, Salı"`
  - `formatPhone("+905321234567") == "0532 123 45 67"`
  - `statusLabel("NoShow") == "Gelmedi"`
- [ ] **Step 2:** Sunucuyu `dotnet run` ile başlat. Başsız Edge `--dump-dom` ile `http://localhost:<port>/tests/shared.test.html` adresini aç → FAIL.
- [ ] **Steps 3–4:** Uygula ve tekrar çalıştır → `N/N geçti`.
- [ ] **Step 5: Commit:** `feat(web): ortak API, tarih ve biçimleme yardımcıları`

---

### Task 15: Panel giriş ve kayıt, panel iskeleti ve Bugün sekmesi

**Files:** Create `web/app/login.html`, `web/app/register.html`, `web/app/auth.js`, `web/app/index.html`, `web/app/app.js`, `web/app/app.css`, `web/app/today.js`, `web/app/appointment-dialog.js`

**Interfaces:**
- Consumes: Task 14'teki yardımcılar ve Task 9 ile 11'deki API'ler.
- Produces:
  - `appointment-dialog.js`:
    - `openAppointmentDetail(appointment, { onChange })`: Durum, Geldi, Gelmedi, Düzenle ve İptal işlemleri.
    - `openAppointmentForm({ date?, start?, end?, appointment?, onSaved })`: Müşteri arama, satır içi yeni müşteri formu, tarih, başlangıç ve bitiş saati, çakışma uyarısı.
    - Bu iki fonksiyonu Task 16 ve 17 de kullanır.
  - `app.js`:
    - Açılışta `GET /api/auth/me` çağrılır, 401 dönerse giriş sayfasına yönlendirilir.
    - Sekmeler `role="tablist"` ile kurulur, ok tuşlarıyla gezilir. `#today`, `#clients`, `#calendar`, `#settings` yönlendirmesi yapılır.
    - `registerTab(id, { render(container) })`

- [ ] **Step 1:** Giriş ve kayıt sayfalarını yaz. Hata mesajları formun altında `role="alert"` ile görünür.
- [ ] **Step 2:** Panel iskeletini ve Bugün sekmesini yaz: liste, durum etiketleri, "Randevu ekle".
- [ ] **Step 3:** Randevu iletişim kutularını yaz.
- [ ] **Step 4: Doğrula** (demo hesabı ve başsız Edge ile ekran görüntüsü ve DOM kontrolü):
  - Giriş yapılıyor ve Bugün sekmesinde 3 ya da daha fazla satır görünüyor.
  - Yeni müşteri ile randevu eklenince listede görünüyor.
  - Çakışan saat girilince iletişim kutusunda "Bu saatte başka bir randevu var." uyarısı çıkıyor ve kayıt yapılmıyor.
  - İptal edilen randevu soluk görünüyor ve aynı saate yeni randevu eklenebiliyor.
  - 360px genişlikte taşma yok.
  - Sekmeler klavyeyle geziliyor.
- [ ] **Step 5: Commit:** `feat(web): panel girişi, Bugün sekmesi ve randevu iletişim kutuları`

---

### Task 16: Müşteriler sekmesi

**Files:** Create `web/app/clients.js`. Modify `web/app/app.css`

- [ ] **Step 1:** Arama çubuğu (300 ms gecikmeyle `GET /api/clients?query=`), liste (ad, telefon ve "Bilgileri eksik" etiketi), "Müşteri ekle" ve müşteri ayrıntısı. Ayrıntıda bilgiler düzenlenebilir; gelecek ve geçmiş randevular listelenir, bir satıra tıklanınca `openAppointmentDetail` açılır.
- [ ] **Step 2: Doğrula:**
  - "sule" araması "Şule …" müşterisini buluyor.
  - Aynı telefonla müşteri eklenince "Bu telefonla kayıtlı bir müşteri var." mesajı ve "Müşteriyi aç" bağlantısı çıkıyor.
  - 360px genişlikte taşma yok.
- [ ] **Step 3: Commit:** `feat(web): Müşteriler sekmesi`

---

### Task 17: Takvim sekmesi

**Files:** Create `web/app/calendar.js`. Modify `web/app/app.css`

- [ ] **Step 1: Haftalık görünüm.** 7 sütun ve 07:00–21:00 arası saat çizgileri. Randevular saat bloğu olarak çizilir; iptal edilenler soluk görünür. Bu aralığın dışında kalan randevular sütunun üstünde ya da altında "+1 erken/geç" işaretiyle gösterilir. Boş bir alana tıklanınca o güne ve 30 dakikaya yuvarlanmış saate göre `openAppointmentForm` açılır. Bir bloğa tıklanınca `openAppointmentDetail` açılır.
- [ ] **Step 2: Aylık görünüm.** `monthGrid` kullanılır. Her günde randevu sayısı ve ilk 2 randevunun saati gösterilir. Bir güne tıklanınca o gün için form açılır.
- [ ] **Step 3: Gezinme.** Önceki ve sonraki dönem, "Bugün" ve Haftalık/Aylık geçişi. API'ye yalnızca görünen aralık için `from`/`to` sorgusu atılır.
- [ ] **Step 4: Doğrula:**
  - Demo hesabıyla haftalık ve aylık ekran görüntüleri alınır.
  - Takvimden eklenen randevu doğru güne ve saate düşüyor.
  - 360px genişlikte haftalık görünüm kendi kabı içinde yatay kayıyor, sayfa `scrollWidth == clientWidth` kalıyor.
- [ ] **Step 5: Commit:** `feat(web): haftalık ve aylık takvim`

---

### Task 18: Ayarlar sekmesi ve rezervasyon sayfaları

**Files:** Create `web/app/settings.js`, `web/r/index.html`, `web/r/booking.js`, `web/r/cancel.html`, `web/r/cancel.js`, `web/r/booking.css`

- [ ] **Step 1: Ayarlar.** Her gün için açık/kapalı onay kutusu ile başlangıç ve bitiş saati, seans süresi, kaydet. Rezervasyon linki ve "Kopyala" düğmesi (`navigator.clipboard`, başarı bildirimi `role="status"` ile). Alan hataları ilgili alanın altında görünür.
- [ ] **Step 2: `/r/{slug}`.** Slug adres çubuğundan okunur. Sağlayıcı adı ve seans süresi gösterilir. Bugünden başlayan 14 günlük gün düğmeleri (kapalı günler devre dışı), seçilen günün saat düğmeleri, form (ad soyad, telefon, e-posta) ve "Randevu al". Başarılı olursa onay ekranında tarih, saat ve kopyalanabilir iptal linki gösterilir. 409 dönerse uyarı çıkar ve saatler yeniden yüklenir. Bilinmeyen slug için "Bu rezervasyon linki bulunamadı." gösterilir.
- [ ] **Step 3: `/r/iptal/{token}`.** Randevu bilgisi gösterilir. `canCancel` ise onaylı iptal düğmesi; değilse durum mesajı.
- [ ] **Step 4: Doğrula:**
  - Ayarlarda Cumartesi açılınca rezervasyon sayfasında Cumartesi saatleri görünüyor.
  - Linkten alınan randevu panelin Bugün ya da Takvim görünümünde görünüyor.
  - İptal linkiyle iptal edilen saat rezervasyon sayfasında yeniden görünüyor.
  - 360px genişlikte taşma yok, klavyeyle tamamlanabiliyor.
- [ ] **Step 5: Commit:** `feat(web): ayarlar ve danışan rezervasyon sayfaları`

---

### Task 19: CLAUDE.md, son doğrulama ve PR

**Files:** Modify `CLAUDE.md`

- [ ] **Step 1:** Spec'in "CLAUDE.md güncellemesi" bölümüne göre güncelle. Depo yapısı, backend için C#/.NET izni ve yalnızca listelenen test paketleri, web için HTML/CSS/JS kuralı, npm yasağı, çalıştırma ve test komutları, demo hesabı eklenir. Git onay kuralı aynen korunur.
- [ ] **Step 2: Tam doğrulama:**
  - `dotnet test backend/Ritma.sln` → hepsi geçmeli.
  - `web/tests/signup-form.test.html` → `8/8 geçti`.
  - `web/tests/shared.test.html` → hepsi geçmeli.
- [ ] **Step 3: Commit:** `docs: CLAUDE.md yeni yapıya göre güncellendi`
- [ ] **Step 4:** `git push -u origin feature/backend`. `gh` kurulu olmadığı için `main`'e karşı başlık ve açıklaması dolu PR oluşturma sayfası tarayıcıda açılır. Açıklamada kapsam, test sonuçları, demo hesabı ve dış kalanlar yer alır. Kullanıcıya bildirilir. Merge yapılmaz.
