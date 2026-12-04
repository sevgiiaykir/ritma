# PostgreSQL (Neon) hazırlığı Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** API, Development'ta bağlantı değerini `.env`'den okusun, açılışta Neon'a bağlanıp `SELECT 1` çalıştırsın, numaralı SQL betikleriyle tabloları oluştursun ve sonucu gizli değer sızdırmadan Türkçe loglasın; depolar bellekte kalsın.

**Architecture:** `.env` okuyucusu `Ritma.Api/Configuration` içinde, paketsiz. Npgsql yalnızca `Ritma.Infrastructure/Postgres` altında: veri kaynağı tembel (ilk kullanımda) oluşturulur, böylece hatalı bağlantı değeri açılışı çökertmez. `DatabaseStartup` her hatayı sabit bir Türkçe nedene çevirir; istisna mesajı asla loglanmaz.

**Tech Stack:** .NET 10, ASP.NET Core Minimal API, Npgsql 11.0.0 (restore başarısız olursa en yeni 10.x), xUnit.

**Spec:** `docs/superpowers/specs/2026-12-04-postgres-setup-design.md`

## Global Constraints

- Yalnızca `Npgsql` eklenir, yalnızca `backend/src/Ritma.Infrastructure/Ritma.Infrastructure.csproj`'a. EF Core, Dapper vb. yok. `Ritma.Core` değişmez.
- Bağlantı metni, parola, sunucu adı, kullanıcı adı ve istisna mesajları (`ex.Message`) hiçbir loga, hata mesajına ya da test çıktısına yazılmaz.
- Claude `.env` dosyasını okumaz, değiştirmez, komutta adını geçirmez (hook engeller). Testler gerçek `.env` yerine geçici klasörde `.env` adlı dosya oluşturur; bu dosyalar kodda `Path.Combine(dir, ".env")` ile kurulur.
- `.env` yalnızca `builder.Environment.IsDevelopment()` iken okunur. Ortam değişkeni `.env`'den önceliklidir.
- Bağlantı kurulamasa da API açılır. Bellekteki depolar ve demo verisi değişmez.
- Testler ağa çıkmaz; tek istisna `.invalid` alan adının çözülememesi (dışarıya istek gitmez).
- Npgsql'e `ILoggerFactory` bağlanmaz (`UseLoggerFactory` çağrılmaz); Npgsql'in kendi logları kapalı kalır.
- Log metinleri birebir: `Veritabanı bağlantı değeri yok (ConnectionStrings:Ritma); veriler yalnızca bellekte.` / `Veritabanı bağlantısı başarılı.` / `Veritabanı şeması güncel ({Count} yeni betik çalıştı).` / `Veritabanına bağlanılamadı: {Reason}`.
- Log kategorisi: `Ritma.Database`.
- Çalışmış bir SQL betiği değiştirilmez; değişiklik yeni numaralı betikle yapılır.
- Commit adımları kullanıcıdan açık onay alınmadan çalıştırılmaz (her commit için ayrı onay). Commit mesajında `.env` geçmez (hook engeller); "gizli değer dosyası" denir.

## Review Focus

1. **Windows'ta oluşturulmuş `.env` (UTF-8 BOM, CRLF):** BOM ilk adın başına yapışırsa değer sessizce bulunamaz. Beklenen: BOM'lu ve CRLF'li dosyada ad doğru okunur. → Task 1 `Load_FileWithBomAndCrlf_ReadsKey`.
2. **Bağlantı metninde `=` ve `;`:** Değer ilk `=`'den bölünmezse bağlantı metni kırpılır. → Task 1 `Parse_ValueWithEqualsAndSemicolons_KeepsWholeValue`.
3. **Boş değer (`ConnectionStrings__Ritma=`):** Kullanıcı değeri girmeyi unuttu. Beklenen: "bağlantı değeri yok" bilgi logu, hata değil. → Task 2 `Startup_EmptyConnectionString_LogsMissing`.
4. **Neon panelinden kopyalanan `postgresql://…` adresi:** Npgsql bunu `ArgumentException` ile reddeder ve mesajında adresi tekrarlar. Beklenen: "bağlantı değeri biçimi geçersiz", logda adres yok, API açık. → Task 2 `Startup_BadConnectionString_DoesNotLeakSecrets` (URI satırı).
5. **Yanlış parola / ulaşılamayan sunucu:** Beklenen: sabit neden metni, API açık, gizli değer yok. → Task 2 `Describe_*` ve `.invalid` satırı.

---

### Task 1: `.env` okuyucusu

**Files:**
- Create: `backend/src/Ritma.Api/Configuration/DotEnvFile.cs`
- Modify: `backend/src/Ritma.Api/Program.cs` (`CreateBuilder` satırından hemen sonra)
- Modify: `CLAUDE.md` (Komutlar → "Zorunlu adres ayarları" yanına: Development'ta `ConnectionStrings__Ritma` `.env`'den okunur, dosya API klasöründen yukarı aranır, ortam değişkeni önceliklidir, şablon `backend/.env.example`)
- Test: `backend/tests/Ritma.Api.Tests/DotEnvFileTests.cs`

**Interfaces:**
- Produces:
  - `public static IReadOnlyDictionary<string, string> DotEnvFile.Parse(IEnumerable<string> lines)` — **ham adları** döner (`ConnectionStrings__Ritma`); `__` → `:` dönüşümü `Load`'da, ortam değişkeni karşılaştırmasından sonra yapılır.
  - `public static string? DotEnvFile.Find(string startDirectory)` — `startDirectory`'den köke kadar ilk `.env` yolunu ya da `null`.
  - `public static IReadOnlyDictionary<string, string> DotEnvFile.Load(string startDirectory, Func<string, string?> getEnvironmentVariable)` — dosya yoksa boş sözlük; ortam değişkeni olarak tanımlı (null olmayan) adları atlar; adlardaki `__`'yu `:` yapar.

- [ ] **Step 1: Write the failing tests** (`DotEnvFileTests`, her test kendi geçici klasörünü `Directory.CreateTempSubdirectory()` ile açar ve `finally`'de siler)

```csharp
Parse_SkipsBlankAndCommentLines            // ["", "  ", "# x", "A=1"] → {A:"1"}
Parse_ValueWithEqualsAndSemicolons_KeepsWholeValue
    // "ConnectionStrings__Ritma=Host=h;Password=p=q;SSL Mode=Require"
    // → value == "Host=h;Password=p=q;SSL Mode=Require"
Parse_TrimsAndStripsMatchingQuotes         // " A = \"x y\" " → A:"x y";  "B='z'" → B:"z";  "C=\"q" → C:"\"q"
Parse_InvalidLine_ThrowsWithLineNumberOnly
    // ["A=1", "gizli-satir"] → InvalidOperationException; Message contains "2. satır", not contains "gizli"
    // ["=deger"] → InvalidOperationException (ad boş)
Find_ReturnsNearestUpward                  // root/.env ve root/a/.env varken Find(root/a/b) == root/a/.env
Find_NoFileInTempTree_ReturnsNullOrOutside // dosyasız geçici ağaçta sonuç null ya da geçici kökün dışında (bkz. not)
Load_EnvironmentVariableWins               // .env: "A__B=dosya"; getEnv("A__B") = "ortam" → sonuçta "A:B" yok
Load_MapsDoubleUnderscoreToColon           // "ConnectionStrings__Ritma=x" → key "ConnectionStrings:Ritma"
Load_FileWithBomAndCrlf_ReadsKey           // File.WriteAllText(path, "ConnectionStrings__Ritma=x\r\nB=y\r\n",
                                           //   new UTF8Encoding(true)) → "ConnectionStrings:Ritma" == "x", "B" == "y"
```

Not: geçici klasörün üst klasörlerinde bir `.env` bulunmadığı garanti edilemez; bu yüzden `null` şart koşulmaz.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test backend/tests/Ritma.Api.Tests --filter DotEnvFileTests`
Expected: derleme hatası (`DotEnvFile` yok).

- [ ] **Step 3: Implement `DotEnvFile` in `backend/src/Ritma.Api/Configuration/DotEnvFile.cs`**

Dosya `File.ReadAllLines` ile okunur (BOM'u ve CRLF'yi kendisi temizler). Hata metni: `.env dosyasının {n}. satırı geçersiz; satırlar AD=DEĞER biçiminde olmalı.` Tırnak yalnızca değerin iki ucunda aynı tırnak varsa atılır.

- [ ] **Step 4: Wire into `Program.cs`**

`CreateBuilder` satırından hemen sonra:

```csharp
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddInMemoryCollection(
        DotEnvFile.Load(builder.Environment.ContentRootPath, Environment.GetEnvironmentVariable)!);
}
```

(`AddInMemoryCollection` `IEnumerable<KeyValuePair<string, string?>>` bekler; gerekirse dönüştür.)

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test backend/Ritma.sln`
Expected: tümü geçer (mevcut testler "Testing" ortamında olduğu için `.env` okunmaz).

- [ ] **Step 6: Commit (yalnızca kullanıcı onayıyla)**

```bash
git add CLAUDE.md backend/src/Ritma.Api/Configuration/DotEnvFile.cs backend/src/Ritma.Api/Program.cs backend/tests/Ritma.Api.Tests/DotEnvFileTests.cs
git commit -m "feat(api): Development'ta gizli değer dosyasından ayar okuma"
```

---

### Task 2: Npgsql, bağlantı denemesi ve güvenli loglama

**Files:**
- Modify: `backend/src/Ritma.Infrastructure/Ritma.Infrastructure.csproj` (`Npgsql` PackageReference)
- Create: `backend/src/Ritma.Infrastructure/Postgres/DatabaseErrors.cs`
- Create: `backend/src/Ritma.Infrastructure/Postgres/DatabaseStartup.cs`
- Modify: `backend/src/Ritma.Infrastructure/ServiceCollectionExtensions.cs`
- Modify: `backend/src/Ritma.Api/Program.cs`
- Modify: `CLAUDE.md` (Teknoloji, Yasaklar, Proje Özeti "veriler bellekte" cümlesi, Komutlar: açılış logu)
- Test: `backend/tests/Ritma.Api.Tests/DatabaseStartupTests.cs`, `backend/tests/Ritma.Api.Tests/LogCapture.cs`

**Interfaces:**
- Consumes: Task 1 (`ConnectionStrings:Ritma` artık `.env`'den gelebilir).
- Produces:
  - `public static string DatabaseErrors.Describe(Exception ex)` — Spec §3 tablosundaki metinler, birebir:
    - `ArgumentException` → `bağlantı değeri biçimi geçersiz (Host=…;Database=… biçimi beklenir)`
    - `PostgresException` `28P01`/`28000` → `kullanıcı adı ya da parola yanlış`
    - `PostgresException` `3D000` → `veritabanı bulunamadı`
    - diğer `PostgresException` → `veritabanı hatası (kod: {SqlState})`
    - `NpgsqlException` → `sunucuya ulaşılamadı`
    - diğer → `beklenmeyen hata ({ex.GetType().Name})`
    (`PostgresException` `NpgsqlException`'dan türer; sıra önemli.)
  - `public static IServiceCollection AddRitmaPostgres(this IServiceCollection services, string connectionString)` — `NpgsqlDataSource`'u **fabrika ile** singleton kaydeder (`sp => NpgsqlDataSource.Create(connectionString)`), böylece biçim hatası ilk çözümlemede, `DatabaseStartup` içinde yakalanır.
  - `public static Task DatabaseStartup.RunAsync(IServiceProvider services, ILogger logger, CancellationToken ct = default)` — hiçbir zaman fırlatmaz. `NpgsqlDataSource` kayıtlı değilse "bağlantı değeri yok" bilgi logu. Varsa: çözümle, bağlantı aç, `SELECT 1`, "bağlantısı başarılı" bilgi logu. Task 3 buraya betik adımını ekler. Hata → `logger.LogWarning("Veritabanına bağlanılamadı: {Reason}", DatabaseErrors.Describe(ex))` — istisna nesnesi `LogWarning`'e **verilmez** (verilirse mesajı ve yığını loga düşer).

- [ ] **Step 1: Add package and CLAUDE.md exception**

Run: `dotnet add backend/src/Ritma.Infrastructure package Npgsql --version 11.0.0`
Expected: restore başarılı. (Başarısızsa `dotnet package search Npgsql --exact-match` ile en yeni 10.x seçilir ve kullanıcıya söylenir.)

`CLAUDE.md`: Teknoloji'ye "Veritabanı sürücüsü olarak yalnızca `Npgsql`, yalnızca `Ritma.Infrastructure`'da" ve Yasaklar'daki NuGet maddesine aynı istisna.

- [ ] **Step 2: Write the failing tests**

`LogCapture.cs`: `ILoggerProvider` + `ILogger` uygulaması; `ConcurrentQueue<(string Category, LogLevel Level, string Message)>` tutar; `Message` = `formatter(state, exception)` **artı** `exception?.ToString()` (istisna loga verilirse test bunu yakalasın).

`DatabaseStartupTests.cs`:

```csharp
Describe_MapsKnownErrors   // Theory:
    // new ArgumentException("postgresql://gizli") → starts with "bağlantı değeri biçimi geçersiz"
    // new PostgresException("gizli", "FATAL", "FATAL", "28P01") → "kullanıcı adı ya da parola yanlış"
    // ... "3D000" → "veritabanı bulunamadı"; "42P01" → "veritabanı hatası (kod: 42P01)"
    // new NpgsqlException("gizli") → "sunucuya ulaşılamadı"
    // new InvalidOperationException("gizli") → "beklenmeyen hata (InvalidOperationException)"
    // her durumda Assert.DoesNotContain("gizli", result)

Startup_NoConnectionString_LogsMissing
    // RitmaFactory + LogCapture; CreateClient(); "Ritma.Database" kategorisinde
    // "Veritabanı bağlantı değeri yok (ConnectionStrings:Ritma); veriler yalnızca bellekte." var

Startup_EmptyConnectionString_LogsMissing
    // ConnectionStrings:Ritma = "" → aynı bilgi logu, uyarı yok

Startup_BadConnectionString_DoesNotLeakSecrets   // Theory:
    // "Host=gizli-sunucu.invalid;Username=gizli-kullanici;Password=gizli-parola;Timeout=5"
    //     → "Veritabanına bağlanılamadı: sunucuya ulaşılamadı"
    // "postgresql://gizli-kullanici:gizli-parola@gizli-sunucu.invalid/ritma"
    //     → "Veritabanına bağlanılamadı: bağlantı değeri biçimi geçersiz (Host=…;Database=… biçimi beklenir)"
    // her ikisinde: GET /api/public/providers/yok → 404 (API açık); toplanan HİÇBİR log satırında "gizli" yok
```

Testler için `DatabaseFactory : RitmaFactory` (ctor'da bağlantı değeri ve `LogCapture` alır; `UseSetting("ConnectionStrings:Ritma", value)` ve `ConfigureLogging(l => l.AddProvider(capture))`).

- [ ] **Step 3: Run tests to verify they fail**

Run: `dotnet test backend/tests/Ritma.Api.Tests --filter DatabaseStartupTests`
Expected: derleme hatası (`DatabaseErrors`, `DatabaseStartup` yok).

- [ ] **Step 4: Implement `DatabaseErrors`, `DatabaseStartup`, `AddRitmaPostgres`**

- [ ] **Step 5: Wire into `Program.cs`**

Servis kayıtlarında: `GetConnectionString("Ritma")` `IsNullOrWhiteSpace` değilse `AddRitmaPostgres`. `app.Build()` sonrası, demo verisinden önce:
`await DatabaseStartup.RunAsync(app.Services, app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Ritma.Database"));`

- [ ] **Step 6: Run tests to verify they pass**

Run: `dotnet test backend/Ritma.sln`
Expected: tümü geçer.

- [ ] **Step 7: Güvenlik kontrolü (CLAUDE.md kuralı)**

`DatabaseStartup`'taki uyarı loguna geçici olarak `ex`'i ekle (`LogWarning(ex, …)`), `Startup_BadConnectionString_DoesNotLeakSecrets` testinin **başarısız** olduğunu gör, değişikliği geri al, testin yeniden geçtiğini gör. Test yine geçiyorsa `LogCapture`'ın istisnayı mesaja eklediğini kontrol et.

- [ ] **Step 8: Commit (yalnızca kullanıcı onayıyla)**

```bash
git add CLAUDE.md backend/src/Ritma.Infrastructure backend/src/Ritma.Api/Program.cs backend/tests/Ritma.Api.Tests/DatabaseStartupTests.cs backend/tests/Ritma.Api.Tests/LogCapture.cs
git commit -m "feat(infra): Npgsql ile açılışta veritabanı bağlantı denemesi"
```

---

### Task 3: Numaralı betikler ve ilk şema

**Files:**
- Create: `backend/src/Ritma.Infrastructure/Postgres/Migrations/001_initial.sql` (Spec §5'teki SQL, birebir)
- Create: `backend/src/Ritma.Infrastructure/Postgres/SchemaScripts.cs`
- Create: `backend/src/Ritma.Infrastructure/Postgres/SchemaMigrator.cs`
- Modify: `backend/src/Ritma.Infrastructure/Ritma.Infrastructure.csproj` (`<EmbeddedResource Include="Postgres\Migrations\*.sql" />`)
- Modify: `backend/src/Ritma.Infrastructure/Postgres/DatabaseStartup.cs`
- Modify: `CLAUDE.md` (Kurallar: betik kuralı; Depo yapısı: `Postgres/Migrations`)
- Test: `backend/tests/Ritma.Api.Tests/SchemaScriptsTests.cs`

**Interfaces:**
- Consumes: Task 2 `DatabaseStartup.RunAsync`, `NpgsqlDataSource`.
- Produces:
  - `public sealed record SchemaScript(string Id, string Sql);`
  - `public static IReadOnlyList<SchemaScript> SchemaScripts.Load()` — gömülü kaynaklardan `Postgres/Migrations/*.sql`; `Id` = uzantısız dosya adı (`001_initial`); `string.CompareOrdinal`'e göre sıralı.
  - `public static Task<int> SchemaMigrator.ApplyAsync(NpgsqlDataSource dataSource, IReadOnlyList<SchemaScript> scripts, CancellationToken ct = default)` — çalışan yeni betik sayısı.

- [ ] **Step 1: Write the failing tests**

```csharp
Load_ReturnsInitialScriptFirst     // Load()[0].Id == "001_initial"; Sql contains "CREATE TABLE providers"
Load_IdsAreNumberedAndSorted       // her Id ^\d{3}_[a-z0-9_]+$; Id listesi CompareOrdinal ile sıralı ve tekrarsız
Initial_HasOverlapConstraint       // Sql contains "EXCLUDE USING gist" ve "WHERE (status <> 'Cancelled')"
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test backend/tests/Ritma.Api.Tests --filter SchemaScriptsTests`
Expected: derleme hatası (`SchemaScripts` yok).

- [ ] **Step 3: Add `001_initial.sql` and implement `SchemaScripts`**

- [ ] **Step 4: Implement `SchemaMigrator.ApplyAsync`**

Tek işlem (transaction): `SELECT pg_advisory_xact_lock(727146201)` → `CREATE TABLE IF NOT EXISTS schema_migrations (id text PRIMARY KEY, applied_at timestamptz NOT NULL)` → `SELECT id FROM schema_migrations` → kayıtlı olmayan her betik için betiği çalıştır ve `INSERT INTO schema_migrations (id, applied_at) VALUES ($1, now())` → commit. Hata olursa işlem geri alınır, istisna yukarı (`DatabaseStartup`) çıkar.

- [ ] **Step 5: `DatabaseStartup`'a bağla**

`SELECT 1` başarılı logundan sonra `ApplyAsync(dataSource, SchemaScripts.Load())` ve `Veritabanı şeması güncel ({Count} yeni betik çalıştı).` bilgi logu. Hata yolu Task 2'deki gibi.

- [ ] **Step 6: Run tests to verify they pass**

Run: `dotnet test backend/Ritma.sln`
Expected: tümü geçer.

- [ ] **Step 7: Commit (yalnızca kullanıcı onayıyla)**

```bash
git add CLAUDE.md backend/src/Ritma.Infrastructure backend/tests/Ritma.Api.Tests/SchemaScriptsTests.cs
git commit -m "feat(infra): numaralı SQL betikleri ve ilk şema"
```

---

### Task 4: Kullanıcıyla Neon doğrulaması

Bu görevde kod yazılmaz; Claude `.env`'i okuyamadığı için doğrulamayı kullanıcı yapar.

- [ ] **Step 1: Kullanıcıdan API'yi çalıştırmasını iste**

Kullanıcı (kendi terminalinde): `dotnet run --project backend/src/Ritma.Api`
Expected logda: `Veritabanı bağlantısı başarılı.` ve `Veritabanı şeması güncel (1 yeni betik çalıştı).`
Uyarı görünürse neden metnine göre kullanıcı `.env`'i düzeltir (ör. "biçimi geçersiz" → `postgresql://` adresini `Host=…` biçimine çevirir).

- [ ] **Step 2: İkinci çalıştırma**

Expected: `Veritabanı şeması güncel (0 yeni betik çalıştı).`

- [ ] **Step 3: Neon paneli**

Kullanıcı Tables bölümünde `providers`, `clients`, `appointments`, `schema_migrations` tablolarını görür.

- [ ] **Step 4: PR (yalnızca kullanıcı onayıyla)**

Push ve PR sayfası `CLAUDE.md` Git bölümündeki yöntemle, ayrı onayla. PR'ı kullanıcı oluşturur ve merge eder.
