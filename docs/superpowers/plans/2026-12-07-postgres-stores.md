# Depoların PostgreSQL'e Taşınması: Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `ConnectionStrings:Ritma` verildiğinde sağlayıcı, müşteri ve randevu verileri Neon PostgreSQL'de kalıcı olarak dursun; değer yoksa API bugünkü gibi bellekte çalışsın.

**Architecture:** Core'daki depo arayüzleri aynı kalır. Infrastructure'a üç PostgreSQL deposu (elle yazılmış, parametreli SQL; `Npgsql`) eklenir. Kilit süreç içi kalır (`InMemoryProviderLock`), veritabanı kuralları yedektir; ihlaller Core'daki yeni `StoreConflictException` ile servislere taşınıp bugünkü Türkçe mesajlara çevrilir. Açılışta bağlantı ya da şema hatası API'yi durdurur.

**Tech Stack:** .NET 10, ASP.NET Core Minimal API, Npgsql 11.0.0, xunit 2.9.3.

**Spec:** `docs/superpowers/specs/2026-12-07-postgres-stores-design.md`

## Global Constraints

- Yalnızca `Npgsql` (yalnızca `Ritma.Infrastructure`); EF Core, Dapper, yeni NuGet paketi yok. `Ritma.Core` ASP.NET Core ve Npgsql türü kullanmaz.
- `001_initial.sql` değiştirilmez; şema değişikliği `002_client_search.sql` ile.
- Her SQL değeri parametre olarak verilir; kullanıcı metni SQL'e birleştirilmez.
- Bağlantı metni, parola, sunucu/kullanıcı adı ve istisna mesajları loga, hata mesajına, test çıktısına yazılmaz; nedenler yalnızca `DatabaseErrors.Describe` ile.
- Claude gizli değer dosyasını okumaz, göstermez; komut satırında adı geçmez.
- Kullanıcının gördüğü metinler Türkçe; dosya, sınıf adları İngilizce.
- Saatler `TimeProvider`/`RitmaTime` ile. Okunan bütün `DateTimeOffset` değerleri `RitmaTime.ToLocal` ile İstanbul ofsetine çevrilir; yazarken UTC'ye çevrilir (Npgsql `timestamptz`'e yalnızca ofset 0 yazar).
- API açılışı hiçbir kaydı kendiliğinden silmez. Demo sıfırlama yalnızca `--reset-demo-data` bayrağıyla, yalnızca Development + veritabanı modunda.
- **Her commit kullanıcının o seferlik açık onayıyla yapılır** (`CLAUDE.md`). Push, PR, merge yok.
- Komutlar Git Bash'te depo kökünden çalıştırılır.

## Review Focus

- **Arama metninde `%`, `_` veya `\` var** (ör. "50%"): joker gibi değil, harfiyen aranmalı. → Task 3, `Search_TreatsLikeWildcardsLiterally`.
- **Gece yarısına yakın randevu** (İstanbul'da 00:30, UTC'de önceki gün): `ListAsync` gün sınırlarını İstanbul'a göre doğru vermeli ve okunan `Start` `+03:00` olmalı. → Task 4, `List_UsesIstanbulDayBoundaries`.
- **E-posta büyük harfle girilmiş** (`Demo@Ritma.Local`): giriş bulmalı, aynı e-postanın farklı yazımıyla ikinci kayıt reddedilmeli. → Task 2, `FindByEmail_IgnoresCase` ve `Add_DuplicateEmailDifferentCase_ThrowsProviderEmail`.
- **Kapalı gün içeren çalışma saatleri** (pazar `null`): kaydedilip okunduğunda `null` kalmalı, 09:00 gibi bir varsayılana dönmemeli. → Task 2, `WorkingHours_RoundTripsClosedDays`.
- **Var olan demo hesabıyla Development açılışı** (kullanıcının eklediği müşteri var): açılıştan sonra müşteri ve sağlayıcı `id`'si aynı kalmalı. → Task 6, `Seed_ExistingDemo_LeavesDataUntouched`.

---

## Dosya haritası

| Dosya | Sorumluluk |
|---|---|
| `backend/src/Ritma.Core/Data/StoreConflictException.cs` (yeni) | `StoreConflict` enum'u ve istisna |
| `backend/src/Ritma.Core/Services/{Provider,Client,Appointment,Booking}Service.cs` | istisnayı Türkçe hataya çevirme |
| `backend/src/Ritma.Infrastructure/Postgres/Migrations/002_client_search.sql` (yeni) | `full_name_folded` sütunu |
| `backend/src/Ritma.Infrastructure/Postgres/PostgresProviderStore.cs`, `PostgresClientStore.cs`, `PostgresAppointmentStore.cs` (yeni) | depolar |
| `backend/src/Ritma.Infrastructure/Postgres/PostgresErrors.cs` (yeni) | `PostgresException` → `StoreConflictException` çevirisi |
| `backend/src/Ritma.Infrastructure/Postgres/PostgresDemoReset.cs` (yeni) | demo müşteri/randevu silme |
| `backend/src/Ritma.Infrastructure/Postgres/DatabaseStartup.cs`, `ServiceCollectionExtensions.cs`, `DemoSeeder.cs` | açılış, kayıt, demo |
| `backend/src/Ritma.Api/Program.cs` | mod seçimi, bayrak |
| `backend/tests/Ritma.Api.Tests/Postgres/` (yeni klasör) | `TestDatabase`, `PostgresFactAttribute`, depo ve demo testleri |
| `backend/.env.example`, `CLAUDE.md` | belgeler |

---

### Task 1: Core'da depo kural ihlali ve servislerdeki karşılığı

**Files:**
- Create: `backend/src/Ritma.Core/Data/StoreConflictException.cs`
- Modify: `backend/src/Ritma.Core/Services/ProviderService.cs`, `ClientService.cs`, `AppointmentService.cs`, `BookingService.cs`
- Test: `backend/tests/Ritma.Core.Tests/Services/StoreConflictMappingTests.cs` (yeni)

**Interfaces:**
- Produces:
  - `public enum StoreConflict { ProviderEmail, ProviderSlug, ClientPhone, AppointmentOverlap }`
  - `public sealed class StoreConflictException(StoreConflict conflict) : Exception` — `public StoreConflict Conflict { get; }`; mesaj yalnızca türü içerir (ör. `$"Store conflict: {conflict}"`), veritabanı mesajı ya da değer içermez; kullanıcıya gösterilmez.

- [ ] **Step 1: Testleri yaz.** Testlerde bellek deposunu saran, belirli bir çağrıda istisna fırlatan küçük sahte depolar kullanılır (test dosyası içinde; ör. `ThrowOnceClientStore : IClientStore`, `AddAsync`'te bir kez `throw new StoreConflictException(StoreConflict.ClientPhone)` öncesinde gerçek müşteriyi iç depoya ekler — eşzamanlı kaydı taklit eder).
  - `Register_StoreReportsDuplicateEmail_ReturnsConflict`: sonuç `ErrorKind.Conflict`, `Title == "Bu e-posta ile kayıtlı bir hesap var."`.
  - `Register_StoreReportsDuplicateSlug_RetriesWithNextSlug`: ilk `AddAsync` `ProviderSlug` fırlatır (o slug'la başka sağlayıcıyı iç depoya ekleyerek); sonuç başarılı, slug `ayse-yilmaz-2`.
  - `CreateClient_StoreReportsDuplicatePhone_ReturnsDuplicatePhone`: `Title == "Bu telefonla kayıtlı bir müşteri var."`, `Detail` `ExistingClientDetail` ve `Id` iç depodaki müşterinin `Id`'si.
  - `CreateAppointment_StoreReportsOverlap_ReturnsConflictTitle`: `Title == "Bu saatte başka bir randevu var."`.
  - `Book_StoreReportsOverlap_ReturnsSlotTaken`: `Title == "Bu saat az önce doldu, lütfen başka bir saat seçin."`.
  - `Book_StoreReportsDuplicatePhone_UsesExistingClient`: randevu başarılı, `ClientId` iç depodaki müşterinin `Id`'si.

- [ ] **Step 2: Çalıştır, başarısız olduğunu gör.** `dotnet test backend/tests/Ritma.Core.Tests --filter StoreConflictMappingTests` → derleme hatası (`StoreConflictException` yok).

- [ ] **Step 3: Uygula.**
  - `ProviderService.RegisterAsync`: `AddAsync`'i `try/catch (StoreConflictException)` içine al. `ProviderEmail` → mevcut e-posta çakışma hatası. `ProviderSlug` → slug döngüsünü bir sonraki sayıdan sürdürüp yeniden dene, en fazla 5 deneme; sonra `Error.Conflict("Kayıt şu anda tamamlanamadı, lütfen tekrar deneyin.")`.
  - `ClientService.CreateAsync`/`UpdateAsync`: `ClientPhone` → `FindByPhoneAsync` ile var olanı oku; bulunursa `DuplicatePhone(existing)`, bulunamazsa `Error.Conflict("Bu telefonla kayıtlı bir müşteri var.")`.
  - `AppointmentService` oluşturma ve saat değiştirme: `AppointmentOverlap` → `FindConflictAsync` ile yeniden ara; bulunursa `ConflictErrorAsync`, bulunamazsa `Error.Conflict(SchedulingHelpers.ConflictTitle)`. Durum değişikliği (`UpdateAsync` çağrısı yapan her yol) de aynı şekilde.
  - `BookingService`: müşteri `AddAsync` `ClientPhone` → `FindByPhoneAsync` ile var olanı kullan; randevu `AddAsync` `AppointmentOverlap` → "Bu saat az önce doldu…" hatası.
  - Diğer `StoreConflict` değerleri yakalanmaz (yeniden fırlatılır).

- [ ] **Step 4: Çalıştır.** `dotnet test backend/Ritma.sln` → hepsi geçer.

- [ ] **Step 5: Güvenlik kuralı kontrolü** (`CLAUDE.md`). `BookingService`'teki overlap `catch`'ini geçici olarak kaldır, `Book_StoreReportsOverlap_ReturnsSlotTaken`'ın başarısız olduğunu gör, geri al.

- [ ] **Step 6: Commit (kullanıcı onayıyla).** `feat(core): depo kural ihlalleri Türkçe hatalara çevriliyor`

---

### Task 2: Test veritabanı altyapısı, `002` betiği ve sağlayıcı deposu

**Files:**
- Create: `backend/src/Ritma.Infrastructure/Postgres/Migrations/002_client_search.sql`, `PostgresErrors.cs`, `PostgresProviderStore.cs`
- Create: `backend/tests/Ritma.Api.Tests/Postgres/TestDatabase.cs`, `PostgresFactAttribute.cs`, `PostgresProviderStoreTests.cs`
- Modify: `backend/.env.example`, `backend/tests/Ritma.Api.Tests/SchemaScriptsTests.cs` (betik sayısı/sırası kontrolü varsa)

**Interfaces:**
- Consumes: Task 1'deki `StoreConflict`, `StoreConflictException`.
- Produces:
  - `internal static class PostgresErrors { public static Exception Translate(PostgresException ex) }` — `23505` + `ConstraintName`: `providers_email_key` → `ProviderEmail`, `providers_slug_key` → `ProviderSlug`, `clients_provider_id_phone_key` → `ClientPhone`; `23P01` (tablo `appointments`) → `AppointmentOverlap`; diğerleri olduğu gibi.
  - `public sealed class PostgresProviderStore(NpgsqlDataSource dataSource) : IProviderStore`
  - Test: `public static class TestDatabase { public static string? ConnectionString { get; } public static string? SkipReason { get; } public static Task<NpgsqlDataSource> ResetAsync() }` — `ResetAsync` Ritma tablolarını ve `schema_migrations`'ı siler (`DROP TABLE IF EXISTS appointments, clients, providers, schema_migrations CASCADE`), `SchemaMigrator.ApplyAsync(ds, SchemaScripts.Load())` çalıştırır.
  - Test: `public sealed class PostgresFactAttribute : FactAttribute` — kurucuda `Skip = TestDatabase.SkipReason`.
  - Test: `[CollectionDefinition("Postgres", DisableParallelization = true)]`; bütün Postgres test sınıfları `[Collection("Postgres")]`.

- [ ] **Step 1: `TestDatabase` ve `PostgresFactAttribute`'u yaz.**
  - Değer: önce `Environment.GetEnvironmentVariable("ConnectionStrings__RitmaTest")`, yoksa `DotEnvFile.Load(AppContext.BaseDirectory, Environment.GetEnvironmentVariable)` sözlüğünden aynı ad.
  - Değer yoksa `SkipReason = "Test veritabanı değeri yok (ConnectionStrings__RitmaTest); PostgreSQL testleri atlandı."`.
  - Geliştirme değeri (`ConnectionStrings__Ritma`, aynı yoldan) test değeriyle aynıysa `ResetAsync` `InvalidOperationException("Test veritabanı geliştirme veritabanıyla aynı; testler çalıştırılmadı.")` fırlatır (atlamaz). Karşılaştırma `NpgsqlConnectionStringBuilder` ile Host+Database+Username üzerinden yapılır. Hiçbir değer yazdırılmaz.

- [ ] **Step 2: `002_client_search.sql` yaz.** `ALTER TABLE clients ADD COLUMN full_name_folded text NOT NULL DEFAULT '';` ardından `ALTER TABLE clients ALTER COLUMN full_name_folded DROP DEFAULT;`. `SchemaScriptsTests` betik listesi bekliyorsa `002`'yi ekle.

- [ ] **Step 3: Sağlayıcı deposu testlerini yaz** (`PostgresProviderStoreTests`, her test `[PostgresFact]`, başta `await TestDatabase.ResetAsync()`):
  - `AddAndFindById_RoundTripsAllFields`: bütün alanlar eşit; `CreatedAt` değeri aynı an ve `Offset == TimeSpan.FromHours(3)`.
  - `FindByEmail_IgnoresCase`: `Ayse@Test.tr` eklenir, `ayse@test.TR` bulur.
  - `FindBySlug_AndSlugExists`.
  - `Update_ChangesNameSessionLengthAndWorkingHours`.
  - `Update_UnknownId_Throws`.
  - `WorkingHours_RoundTripsClosedDays`: pazar `null`, cumartesi 10:00–14:00; okunan `For(DayOfWeek.Sunday)` `null`, cumartesi aynı.
  - `Add_DuplicateEmailDifferentCase_ThrowsProviderEmail`: `StoreConflictException.Conflict == StoreConflict.ProviderEmail`.
  - `Add_DuplicateSlug_ThrowsProviderSlug`.

- [ ] **Step 4: Çalıştır, başarısız olduğunu gör.** `dotnet test backend/tests/Ritma.Api.Tests --filter PostgresProviderStoreTests` → derleme hatası. (Test değeri yoksa derlendikten sonra testler "atlandı" görünür; o durumda kullanıcıdan değeri eklemesi istenir ya da Task 2–4 değer gelene kadar atlanmış testlerle sürdürülür ve bu açıkça raporlanır.)

- [ ] **Step 5: `PostgresErrors` ve `PostgresProviderStore`'u uygula.** `working_hours` için gün adı → `{ "start": "HH:mm", "end": "HH:mm" } | null` biçiminde küçük bir iç DTO ile `System.Text.Json`; parametre türü `NpgsqlDbType.Jsonb`. E-posta araması `lower(email) = lower($1)`. Yazarken `CreatedAt.ToUniversalTime()`. `UpdateAsync` etkilenen satır 0 ise `InvalidOperationException`. `AddAsync` `PostgresException`'ı `PostgresErrors.Translate` ile çevirir.

- [ ] **Step 6: Çalıştır.** Aynı komut → 8/8 geçti (değer varsa). `dotnet test backend/Ritma.sln` → geri kalan her şey geçer.

- [ ] **Step 7: `.env.example`'a ekle:**
  ```
  # Depo testleri için AYRI bir Neon veritabanı ya da dalı. Testler buradaki tabloları siler ve yeniden kurar.
  # Geliştirme değeriyle (ConnectionStrings__Ritma) aynı olursa testler çalışmaz. Boş bırakılırsa bu testler atlanır.
  ConnectionStrings__RitmaTest=Host=ep-ornek-test-123456.eu-central-1.aws.neon.tech;Database=ritma_test;Username=ritma_owner;Password=PAROLA;SSL Mode=Require
  ```

- [ ] **Step 8: Commit (kullanıcı onayıyla).** `feat(infra): PostgreSQL sağlayıcı deposu ve test veritabanı`

---

### Task 3: Müşteri deposu

**Files:**
- Create: `backend/src/Ritma.Infrastructure/Postgres/PostgresClientStore.cs`
- Test: `backend/tests/Ritma.Api.Tests/Postgres/PostgresClientStoreTests.cs`

**Interfaces:**
- Consumes: `TestDatabase`, `PostgresFact`, `PostgresErrors` (Task 2).
- Produces: `public sealed class PostgresClientStore(NpgsqlDataSource dataSource) : IClientStore`

- [ ] **Step 1: Testleri yaz** (her testte iki sağlayıcı `P1`, `P2` `PostgresProviderStore` ile eklenir — FK gereği):
  - `Search_FoldsTurkishAndMatchesPhoneDigits`: `InMemoryStoreTests.ClientSearch_FoldsTurkishAndMatchesPhoneDigits` ile aynı veri ve beklentiler ("sule" → yalnızca P1'deki Şule; "532 123" → Şule; boş sorgu → P1'in iki müşterisi, ada göre sıralı).
  - `Search_OrdersByFoldedNameOrdinal_AndAppliesLimit`: "Zeki", "Can", "Çağla" eklenir → sıra `Çağla`, `Can`, `Zeki` (sadeleştirilmiş `cagla` < `can` < `zeki`, ordinal); test aynı veriyi `InMemoryClientStore`'a da ekleyip iki deponun `Id` dizilerinin eşit olduğunu da doğrular; `limit: 2` → ilk 2.
  - `Search_TreatsLikeWildcardsLiterally`: "Ali_Veli" ve "AliXVeli" eklenir; "ali_v" araması yalnızca "Ali_Veli"yi; "%" araması hiçbirini döndürmez.
  - `Find_OtherProvider_ReturnsNull`.
  - `FindByPhone_ScopedToProvider`.
  - `Update_ChangesFoldedName`: ad "Şule" → "Gül" güncellenince "gul" bulur, "sule" bulmaz.
  - `RoundTrip_NullableFields`: `Email`, `BirthDate`, `Gender` `null` ve dolu halleriyle eşit; `CreatedAt.Offset` `+03:00`.
  - `Add_DuplicatePhoneSameProvider_ThrowsClientPhone`; aynı telefon farklı sağlayıcıda başarılı.

- [ ] **Step 2: Çalıştır, başarısız olduğunu gör.** `--filter PostgresClientStoreTests` → derleme hatası.

- [ ] **Step 3: Uygula.** `full_name_folded = TextFolding.Fold(FullName)` her `Add`/`Update`'te yazılır. Arama: sadeleştirilmiş sorgu ve rakamlar C#'ta hesaplanır; `LIKE` deseni için `\`, `%`, `_` `\` ile kaçırılır, `ESCAPE '\'` kullanılır. Rakam eşleşmesi `regexp_replace(phone, '\D', '', 'g') LIKE $n` ve yalnızca rakam varsa. Sıralama `ORDER BY full_name_folded COLLATE "C"`, `LIMIT $n`. `gender` için `Enum.ToString()`/`Enum.Parse`.

- [ ] **Step 4: Çalıştır.** `--filter PostgresClientStoreTests` → geçti; `dotnet test backend/Ritma.sln` → geçti.

- [ ] **Step 5: Commit (kullanıcı onayıyla).** `feat(infra): PostgreSQL müşteri deposu`

---

### Task 4: Randevu deposu

**Files:**
- Create: `backend/src/Ritma.Infrastructure/Postgres/PostgresAppointmentStore.cs`
- Test: `backend/tests/Ritma.Api.Tests/Postgres/PostgresAppointmentStoreTests.cs`

**Interfaces:**
- Consumes: Task 2–3 depoları (test verisi için).
- Produces: `public sealed class PostgresAppointmentStore(NpgsqlDataSource dataSource) : IAppointmentStore`

- [ ] **Step 1: Testleri yaz:**
  - `RoundTrip_AllFields`: `Status`, `Source`, `CancelToken`, `CancelledAt`, `CancelledBy` (dolu ve `null`); bütün tarihler aynı an ve `Offset == +03:00`.
  - `List_HalfOpenRangeOrderedByStart`: `[from, to)` sınırları (tam `to`'da başlayan dahil değil), başlangıca göre sıralı, başka sağlayıcınınki yok.
  - `List_UsesIstanbulDayBoundaries`: 2026-12-02 00:30 (+03:00) randevusu; `RitmaTime.At(2026-12-02, 00:00)`–`At(2026-12-03, 00:00)` listesinde var, önceki gününkünde yok; okunan `Start.Hour == 0`.
  - `ListByClient_ScopedToProvider`.
  - `FindByCancelToken_FindsAcrossProviders` ve bilinmeyen anahtar → `null`.
  - `Update_ChangesStatusAndTimes`; `Update_UnknownId_Throws`.
  - `Add_OverlappingActive_ThrowsAppointmentOverlap`; iptal edilmiş randevuyla çakışan ekleme başarılı; bitişik (10:00–10:50 ve 10:50–11:40) başarılı.

- [ ] **Step 2: Çalıştır, başarısız olduğunu gör.**

- [ ] **Step 3: Uygula.** Yazarken bütün tarihler `.ToUniversalTime()`; okurken `RitmaTime.ToLocal(reader.GetFieldValue<DateTimeOffset>(i))`. `UpdateAsync` de `PostgresErrors.Translate` kullanır (saat değişikliği çakışabilir).

- [ ] **Step 4: Çalıştır.** Filtreli ve tüm çözüm → geçti.

- [ ] **Step 5: Commit (kullanıcı onayıyla).** `feat(infra): PostgreSQL randevu deposu`

---

### Task 5: Mod seçimi ve açılışta zorunlu bağlantı

**Files:**
- Modify: `backend/src/Ritma.Infrastructure/ServiceCollectionExtensions.cs`, `Postgres/DatabaseStartup.cs`, `backend/src/Ritma.Api/Program.cs`
- Test: `backend/tests/Ritma.Api.Tests/DatabaseStartupTests.cs`, yeni `backend/tests/Ritma.Api.Tests/Postgres/PostgresApiTests.cs`

**Interfaces:**
- Consumes: Task 2–4 depoları.
- Produces:
  - `AddRitmaPostgres(connectionString)` artık veri kaynağı + `PostgresMarker` + üç Postgres deposu + `InMemoryProviderLock` kaydeder; `AddRitmaInMemory()` yalnızca değer yoksa çağrılır.
  - `public sealed class DatabaseStartupException(string reason) : Exception` (Infrastructure/Postgres), `Message == $"Veritabanına bağlanılamadı: {reason}"`, `InnerException == null`.
  - `DatabaseStartup.RunAsync` hata olunca `Error` düzeyinde aynı mesajı loglar ve `DatabaseStartupException` fırlatır.

- [ ] **Step 1: `DatabaseStartupTests`'i güncelle.**
  - `Startup_BadConnectionString_DoesNotLeakSecrets` → `Startup_BadConnectionString_StopsWithoutLeakingSecrets`: `factory.CreateClient()` `DatabaseStartupException` fırlatır (`Assert.Throws`, gerekiyorsa `AggregateException`/iç istisna açılarak); `Message == expected` (mevcut `InlineData` metinleri); `InnerException` `null`; logda `Error` düzeyinde aynı mesaj; hiçbir log ve istisna mesajında "gizli" yok.
  - `Startup_NoConnectionString_LogsMissing` ve `..._Empty...` aynen kalır.
  - Yeni: `NoConnectionString_UsesInMemoryStores`: `IProviderStore` çözümü `InMemoryProviderStore`.

- [ ] **Step 2: `PostgresApiTests` yaz** (`[PostgresFact]`, test değeriyle `RitmaFactory`'den türetilmiş factory, `ConnectionStrings:Ritma` = test değeri, başta `ResetAsync`):
  - `RegisterThenRestart_LoginStillWorks`: kayıt → factory kapatılır → yeni factory → giriş 200.
  - `ClientAndAppointment_SurviveRestart`: müşteri + randevu eklenir, yeni factory'de `GET` ile aynı alanlar; randevu `start` metni `+03:00` ile biter.
  - `ConcurrentBookingsSameSlot_OneSucceeds`: aynı boş saate 5 eşzamanlı `POST /api/public/providers/{slug}/bookings` → tam 1 tane 200, diğerleri 409.

- [ ] **Step 3: Çalıştır, başarısız olduğunu gör.**

- [ ] **Step 4: Uygula.** `Program.cs`: değer varsa `AddRitmaPostgres`, yoksa `AddRitmaInMemory` (ikisi birden değil). `OnValidatePrincipal` yorumundaki "Veriler bellekte" ifadesi düzeltilir (davranış aynı kalır).

- [ ] **Step 5: Çalıştır.** `dotnet test backend/Ritma.sln` → geçti.

- [ ] **Step 6: Güvenlik kuralı kontrolü.** `DatabaseStartup`'ta `throw`'u geçici olarak kaldır, `Startup_BadConnectionString_StopsWithoutLeakingSecrets`'in başarısız olduğunu gör, geri al.

- [ ] **Step 7: Commit (kullanıcı onayıyla).** `feat(api): bağlantı değeri varsa veriler PostgreSQL'de`

---

### Task 6: Demo hesabı: yalnızca yoksa kur, bayrakla sıfırla

**Files:**
- Create: `backend/src/Ritma.Infrastructure/Postgres/PostgresDemoReset.cs`
- Modify: `backend/src/Ritma.Infrastructure/DemoSeeder.cs`, `backend/src/Ritma.Api/Program.cs`
- Test: `backend/tests/Ritma.Api.Tests/Postgres/PostgresDemoTests.cs` (yeni), `backend/tests/Ritma.Api.Tests/DemoAndRoutingTests.cs`

**Interfaces:**
- Produces:
  - `DemoSeeder.SeedAsync(IServiceProvider services)`: `FindByEmailAsync(Email)` ile hesap varsa hiçbir şey yapmadan döner; yoksa bugünkü kurulum.
  - `DemoSeeder.SeedDataAsync(IServiceProvider services, Guid providerId)`: müşteri ve randevuları kurar (`SeedAsync` bunu kullanır).
  - `public static class PostgresDemoReset { public static Task<(int Clients, int Appointments)> DeleteDataAsync(NpgsqlDataSource ds, Guid providerId) }`: tek işlemde önce `appointments`, sonra `clients` (`WHERE provider_id = $1`); silinen sayıları döner.
  - `DemoSeeder.ResetAsync(IServiceProvider services, ILogger logger)`: hesap yoksa `SeedAsync`; varsa `DeleteDataAsync` + `SeedDataAsync`; logda `"Demo verisi sıfırlandı: {Clients} müşteri ve {Appointments} randevu silinip yeniden kuruldu."`.
  - Ayar: `Program.cs` `args` içinde `--reset-demo-data` varsa `builder.Configuration["Demo:ResetData"] = "true"`; mantık yalnızca `Demo:ResetData` ayarına bakar (testler `UseSetting` ile verir).
  - `Demo:ResetData` true ve (ortam Development değil ya da `PostgresMarker` yok) → `InvalidOperationException("Demo verisi yalnızca Development ortamında ve veritabanı bağlantısıyla sıfırlanabilir.")`; API başlamaz.

- [ ] **Step 1: Testleri yaz.**
  - `PostgresDemoTests` (`[PostgresFact]`, Development ortamlı Postgres factory):
    - `Seed_NoDemo_CreatesAccount`: giriş `demo@ritma.local`/`demo1234` 200, 8 müşteri.
    - `Seed_ExistingDemo_LeavesDataUntouched`: ilk açılış; demo hesabına "Test Kişi" müşterisi eklenir; factory kapatılıp yeniden açılır; sağlayıcı `id`'si aynı, 9 müşteri, "Test Kişi" var.
    - `ExistingSession_SurvivesRestart`: ilk factory'de giriş çerezi alınır; ikinci factory'de aynı çerezle `GET /api/clients` 200 (aynı Data Protection anahtarları için iki factory aynı anahtar klasörünü kullanır; gerekiyorsa testte geçici bir klasör ayarlanır).
    - `Reset_RestoresDemoData_KeepsProviderAndOtherAccounts`: başka bir sağlayıcı + müşterisi eklenir; demo'ya "Test Kişi" eklenir; `Demo:ResetData=true` ile açılış → demo sağlayıcı `id`'si aynı, 8 müşteri, "Test Kişi" yok; diğer sağlayıcının müşterisi duruyor; logda sıfırlama satırı.
    - `Reset_InMemoryMode_StopsStartup` ve `Reset_NotDevelopment_StopsStartup`: `CreateClient` belirtilen mesajla `InvalidOperationException`.
  - `DemoAndRoutingTests`: mevcut bellek modu testleri değişmeden geçmeli.

- [ ] **Step 2: Çalıştır, başarısız olduğunu gör.**

- [ ] **Step 3: Uygula.** `Program.cs`'te sıra: `DatabaseStartup.RunAsync` → Development ise `Demo:ResetData` true ise `ResetAsync`, değilse `SeedAsync`. Bayrak kontrolü (hata) `DatabaseStartup`'tan önce yapılır.

- [ ] **Step 4: Çalıştır.** `dotnet test backend/Ritma.sln` → geçti.

- [ ] **Step 5: Güvenlik kuralı kontrolü.** `PostgresDemoReset`'teki `WHERE provider_id = $1` koşulunu geçici olarak kaldır, `Reset_RestoresDemoData_KeepsProviderAndOtherAccounts`'ın başarısız olduğunu gör, geri al.

- [ ] **Step 6: Commit (kullanıcı onayıyla).** `feat(infra): demo hesabı korunuyor, sıfırlama ayrı bayrakla`

---

### Task 7: Belgeler ve uçtan uca doğrulama

**Files:**
- Modify: `CLAUDE.md`

- [ ] **Step 1: `CLAUDE.md`'yi güncelle.**
  - Proje özeti: "Veriler şimdilik bellekte" → bağlantı değeri varsa PostgreSQL'de (kalıcı), yoksa bellekte; değer verilmiş ama ulaşılamıyorsa API başlamaz.
  - Demo hesabı: yalnızca yoksa kurulur; sıfırlama `dotnet run --project backend/src/Ritma.Api -- --reset-demo-data` (yalnızca Development + veritabanı); **Claude bu bayrağı yalnızca kullanıcının o seferlik açık onayıyla kullanır**.
  - Test sunucuları (5098/5099) Development'ta gizli değer dosyasını okuduğu için geliştirme veritabanını kullanır; E2E'nin eklediği müşteriler ve iptal edilen randevular artık kalıcıdır.
  - Backend testleri: `ConnectionStrings__RitmaTest` (ayrı veritabanı); yoksa PostgreSQL testleri atlanır; geliştirme değeriyle aynıysa başarısız olur.
  - Depo yapısı satırı: `Ritma.Infrastructure` artık PostgreSQL depolarını da içerir.

- [ ] **Step 2: Bütün testler.** `dotnet test backend/Ritma.sln` ve `dotnet test frontend/Ritma.Frontend.sln` → geçti; atlanan test sayısı raporlanır (test değeri yoksa > 0).

- [ ] **Step 3: Gerçek veritabanıyla uçtan uca (kullanıcının geliştirme değeriyle).** `CLAUDE.md`'deki test sunucusu komutlarıyla 5099/5098 açılır (API kendi gizli değer dosyasını okur; Claude dosyayı açmaz). API logunda "Veritabanı bağlantısı başarılı." ve "Veritabanı şeması güncel" satırları görülür. Bayrak **verilmez**.
  - E2E: `panel.e2e.html?suite=today,clients,calendar,booking`, `--virtual-time-budget=90000`; "N/N geçti". Neon gecikmesi yüzünden zaman aşımı olursa bütçe artırılır ve raporlanır.
  - Kalıcılık: E2E'den önce demo müşteri sayısı (`GET /api/clients` ile) not edilir; API kapatılıp yeniden açılır; sayı ve demo sağlayıcı `id`'si korunmuş.
  - Sunucular `CLAUDE.md`'deki kurala göre kapatılır.

- [ ] **Step 4: Kullanıcıya rapor.** Geçen/atlanan test sayıları, E2E sonucu, kalıcılık kontrolü; test değeri yoksa PostgreSQL depo testlerinin çalışmadığı açıkça yazılır.

- [ ] **Step 5: Commit (kullanıcı onayıyla).** `docs: CLAUDE.md PostgreSQL depoları ve demo sıfırlama için güncellendi`
