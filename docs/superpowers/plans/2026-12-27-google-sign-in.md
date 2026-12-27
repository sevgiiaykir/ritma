# Google ile Giriş Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Sağlayıcılar Ritma paneline Google hesaplarıyla kayıt olup giriş yapabilsin.

**Architecture:** Tarayıcı Google'a tam sayfa gider ve frontend'deki `/app/google.html` sayfasına döner; bu sayfa kodu JSON POST ile API'ye verir. API kodu Google'da kimlik belgesine çevirir, hesabı Google'ın `sub` değeriyle bulur, açar ya da bir kez parola sorarak bağlar. Frontend proxy'si değişmez.

**Tech Stack:** .NET 10 Minimal API, Npgsql, ASP.NET Core Data Protection (paylaşılan çerçevede), saf HTML/CSS/ES modülleri, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-27-google-sign-in-design.md`

## Global Constraints

- `CLAUDE.md` kuralları geçerlidir. Yeni NuGet paketi yok; proxy başlık listesi ve `/api` JSON kuralı değişmez.
- Commit, push ve PR her seferinde kullanıcının ayrı onayıyla yapılır. "Commit" adımı: mesaj `plain-turkish-commits` becerisiyle yazılır, gösterilir, onay beklenir.
- Kullanıcıya görünen metinler Türkçe, dosya ve sınıf adları İngilizcedir. HTML'de satır içi CSS yoktur.
- Claude gizli değer dosyasını okumaz; `Google__ClientId` ve `Google__ClientSecret` değerlerini kullanıcı girer.
- Kod, kimlik belgesi, e-posta, gizli anahtar ve Google'ın yanıt gövdesi loglanmaz.
- Google adresleri sabittir: `https://accounts.google.com/o/oauth2/v2/auth` ve `https://oauth2.googleapis.com/token`. Kapsam: `openid email profile`.
- Çalışma dalı `main`'den açılan `feature/google-sign-in`.

## Review Focus

1. Dönüş sayfası yenilenir ya da geri tuşuyla parametresiz açılırsa: hata yerine oturum varsa panel, yoksa giriş sayfası (Task 4).
2. Aynı yeni kişi iki cihazdan aynı anda kaydolursa: tek hesap oluşur, ikisi de girer (Task 2). Aynı tarayıcının iki sekmesinde giriş çerezi ortaktır; denemeler başarısız olabilir, yeniden denemek yeterlidir.
3. Google'daki e-posta, kayıtlı e-postadan yalnızca büyük/küçük harfle ayrılıyorsa: ikinci hesap açılmaz, parola sorulur (Task 2).
4. Google adı boş gelirse: ad olarak e-postanın `@` öncesi kullanılır (Task 2).
5. Bağlama ekranında parola önce yanlış, sonra doğru girilirse: ikinci deneme çalışır, Google'a yeniden gidilmez (Task 3).

---

### Task 1: Hesaplarda Google numarasını saklama

**Files:**
- Create: `backend/src/db/migrations/004_google_sign_in.sql`
- Modify: `backend/src/Ritma.Core/Model/Entities.cs`, `backend/src/Ritma.Core/Data/Stores.cs`, `backend/src/Ritma.Core/Data/StoreConflictException.cs`, `backend/src/Ritma.Core/Services/ProviderService.cs` (yalnızca `LoginAsync`), `backend/src/Ritma.Infrastructure/InMemory/InMemoryStores.cs`, `backend/src/Ritma.Infrastructure/Postgres/PostgresProviderStore.cs`, `backend/src/Ritma.Infrastructure/Postgres/PostgresErrors.cs`
- Test: `InMemoryStoreTests.cs`, `ProviderServiceTests.cs`, `StoreConflictMappingTests.cs` (sahte depo yeni metodu uygular), `SchemaScriptsTests.cs`, `Postgres/PostgresProviderStoreTests.cs`, `Postgres/Migration003Tests.cs`; Create `Postgres/Migration004Tests.cs`

**Interfaces:**
- Produces: `Provider.PasswordHash` artık `string?`; `Provider.GoogleSubject` `string?`; `Task<Provider?> IProviderStore.FindByGoogleSubjectAsync(string subject)`; `StoreConflict.ProviderGoogle`.

- [ ] **Step 1: Başarısız testleri yaz**
  - `InMemoryStoreTests.Provider_FindByGoogleSubject_ReturnsOnlyExactMatch`: `"g-1"` bulunur, `"G-1"` ve `"g-2"` `null` döner.
  - `InMemoryStoreTests.Provider_DuplicateGoogleSubject_Throws`: farklı iki hesapta `"g-1"` → `StoreConflictException`, `Conflict == StoreConflict.ProviderGoogle`; ikisi de `null` ise hata yok.
  - `ProviderServiceTests.Login_AccountWithoutPassword_IsUnauthorized`: `PasswordHash = null` hesapta boş ve dolu parola → `ErrorKind.Unauthorized`, `"E-posta veya parola hatalı."`.
  - `SchemaScriptsTests.GoogleSignIn_ScriptKeepsPasswordAccounts`: `004_google_sign_in` SQL'i `ALTER COLUMN password_hash DROP NOT NULL` ve `providers_google_subject_key` içerir.
  - `PostgresProviderStoreTests`: `GoogleSubject = "g-1"`, `PasswordHash = null` gidiş dönüşü; tekrar eden numara → `ProviderGoogle`; `UpdateAsync` numarayı yazar.
  - `Migration004Tests` (`lastScript: "003_client_phone_name"`): eski hesabın `password_hash` değeri aynı kalır, `google_subject IS NULL`; ikisi de boş satır eklemek `PostgresException` (`23514`) verir.
- [ ] **Step 2: Testlerin düştüğünü gör.** `dotnet test backend/Ritma.sln` → derleme hatası: `GoogleSubject` yok.
- [ ] **Step 3: Betiği yaz**

```sql
-- Google ile giriş: hesap, Google'ın değişmeyen kullanıcı numarasıyla (sub) bulunur.
-- Google ile açılan hesabın parolası olmayabilir; mevcut satırlar değişmez.
ALTER TABLE providers ADD COLUMN google_subject text;
CREATE UNIQUE INDEX providers_google_subject_key ON providers (google_subject);
ALTER TABLE providers ALTER COLUMN password_hash DROP NOT NULL;
ALTER TABLE providers ADD CONSTRAINT providers_sign_in_method_check
    CHECK (password_hash IS NOT NULL OR google_subject IS NOT NULL);
```

- [ ] **Step 4: Model, depolar ve `LoginAsync`'i uygula.** Bellek deposunda ekleme ve güncelleme, müşteri deposundaki gibi kilit altında tekillik denetler. `LoginAsync` parolasız hesapta `hasher.Verify` çağırmaz. `Migration003Tests` yalnızca 003'ü ölçsün diye beklenen betik sayısı `2` olur.
- [ ] **Step 5: Testlerin geçtiğini gör.** `dotnet test backend/Ritma.sln` → 0 başarısız. PostgreSQL testleri atlandıysa bu açıkça raporlanır.
- [ ] **Step 6: Commit (onayla).**

### Task 2: Giriş, kayıt ve bağlama kuralları

**Files:**
- Modify: `backend/src/Ritma.Core/Services/ProviderService.cs`
- Create: `backend/src/Ritma.Core/Services/GoogleSignIn.cs`
- Test: Create `backend/tests/Ritma.Core.Tests/Services/GoogleSignInTests.cs` (`ServiceTestBase`'ten türer)

**Interfaces:**
- Consumes: Task 1'in ürettikleri.
- Produces:
  - `record GoogleIdentity(string Subject, string Email, string Name)`
  - `record GoogleSignIn(Provider Provider, bool PasswordRequired)`
  - `Task<Result<GoogleSignIn>> ProviderService.SignInWithGoogleAsync(GoogleIdentity identity)`
  - `Task<Result<Provider>> ProviderService.LinkGoogleAsync(Guid providerId, string subject, string password)`

- [ ] **Step 1: Başarısız testleri yaz**
  - `NewPerson_GetsAccountWithoutPassword`: `PasswordRequired == false`, ad `"Ayşe Yılmaz"`, slug `"ayse-yilmaz"`, `PasswordHash == null`, `GoogleSubject == "g-1"`.
  - `EmptyName_UsesEmailLocalPart`: ad `" "`, e-posta `"ayse@test.tr"` → `"ayse"`.
  - `LinkedAccount_IsFoundBySubject_EvenIfEmailChanged`: aynı `Id` döner, kayıtlı e-posta değişmez.
  - `PasswordAccountWithSameEmail_RequiresPassword_AndIsNotLinked`: kayıt `ayse@test.tr`, Google `AYSE@test.tr` → `PasswordRequired == true`, `GoogleSubject == null`, hesap sayısı artmaz.
  - `EmailOwnedByOtherGoogleAccount_IsConflict`: `ErrorKind.Conflict`, `"Bu e-posta başka bir Google hesabına bağlı."`.
  - `Link_CorrectPassword_Links`: sonraki `SignInWithGoogleAsync` parola istemez; e-posta ve parola girişi de çalışmaya devam eder.
  - `Link_WrongPassword_IsUnauthorized_AndDoesNotLink`: `"Parola hatalı."`.
  - `Link_AccountAlreadyLinkedToOtherSubject_IsConflict`.
  - `ConcurrentFirstSignIns_CreateOneAccount`: `Task.WhenAll` ile iki çağrı → iki başarı, aynı `Id`.
- [ ] **Step 2: Testlerin düştüğünü gör.** `dotnet test backend/tests/Ritma.Core.Tests` → derleme hatası.
- [ ] **Step 3: Uygula.** `RegisterAsync`'teki slug döngüsü özel bir `AddWithUniqueSlugAsync(Provider provider)` metoduna alınır ve iki kayıt yolunda kullanılır. Google yolu aramayı ve eklemeyi `RegistrationLock` içinde yapar; ekleme `ProviderGoogle` ya da `ProviderEmail` ile reddedilirse arama bir kez tekrarlanır (başka sunucu aynı anda eklemiş olabilir).
- [ ] **Step 4: Testlerin geçtiğini gör.** `dotnet test backend/Ritma.sln` → 0 başarısız.
- [ ] **Step 5: Commit (onayla).**

### Task 3: API uç noktaları ve Google bağlantısı

**Files:**
- Create: `backend/src/Ritma.Api/Auth/GoogleOptions.cs`, `Auth/GoogleClient.cs`, `Auth/GoogleCookies.cs`, `Features/GoogleAuthEndpoints.cs`
- Modify: `backend/src/Ritma.Api/Program.cs`, `Features/AuthEndpoints.cs` (`SignInAsync` `internal` olur), `Http/FrontendLinks.cs`, `backend/.env.example`
- Test: Create `backend/tests/Ritma.Api.Tests/GoogleAuthTests.cs`, `GoogleFactory.cs`

**Interfaces:**
- Consumes: Task 2'nin iki metodu.
- Produces:
  - `GoogleOptions? GoogleOptions.Read(IConfiguration config)`; ikisi de boşsa `null`, yalnızca biri varsa eksik ayarın adını (`Google:ClientId` ya da `Google:ClientSecret`) söyleyen `InvalidOperationException`.
  - `string FrontendLinks.GoogleReturn` → `{origin}/app/google.html`
  - `sealed record GoogleHttp(HttpClient Client)`; testler bunu sahte bir `HttpMessageHandler` ile değiştirir.
  - `string GoogleClient.AuthorizationUrl(string state, string nonce, string codeVerifier)` ve `Task<GoogleIdentity?> GoogleClient.RedeemAsync(string code, string codeVerifier, string nonce, CancellationToken ct)`; belge geçersizse `null`, Google'a ulaşılamazsa `HttpRequestException`.
  - HTTP: `GET /api/auth/google` → `{ enabled }`; `POST …/start` → `{ url }`; `POST …/callback` (`code`, `state`) → `{ status, email? }`; `POST …/link` (`password`) → profil.

- [ ] **Step 1: `GoogleFactory`'yi yaz.** `RitmaFactory`'den türer, `Google:ClientId = "test-client"` ve `Google:ClientSecret = "test-secret"` verir. Sahte handler son token isteğinin form alanlarını saklar ve testin belirlediği alanlarla imzasız bir `id_token` döner. Test, `nonce` değerini `start` yanıtındaki adresten okur.
- [ ] **Step 2: Başarısız testleri yaz**
  - `Disabled_ReportsFalse_AndStartIs404` (`RitmaFactory` ile), `OnlyOneSetting_StopsStartup` (iki yön).
  - `Start_ReturnsGoogleUrl_WithPkceAndReturnPage`: `client_id=test-client`, `response_type=code`, `scope=openid email profile`, `code_challenge_method=S256`, `redirect_uri=https://frontend.test/app/google.html`, dolu `state` ve `nonce`; adreste `test-secret` geçmez.
  - `Callback_NewPerson_SignsIn`: `status == "signedIn"`, sonra `/api/auth/me` 200.
  - `Callback_SendsVerifierMatchingChallenge`: token isteğindeki `code_verifier`'ın SHA-256 base64url değeri `code_challenge` ile aynıdır.
  - `Callback_ExistingPasswordAccount_AsksPassword_ThenLinks`: `status == "passwordRequired"`, `/me` 401; yanlış parola 401; doğru parola 200 ve `/me` eski hesabın `id` değerini döner.
  - `Callback_WrongState_Returns400`, `Callback_WithoutCookie_Returns400`, `Callback_SecondUse_Returns400`, `Callback_After10Minutes_Returns400` (sahte saat 11 dakika ilerler): hepsinde Google'a istek gitmez.
  - `Callback_InvalidToken_Returns400` (`[Theory]`): `iss = https://evil.test`, `aud = other`, `exp` geçmişte, `nonce = other`, `email_verified = false`, boş `sub`, bozuk belge; hiçbirinde hesap oluşmaz.
  - `Callback_GoogleUnavailable_Returns502`: `"Google'a şu anda ulaşılamıyor, lütfen tekrar deneyin."`; Google 400 dönerse yanıt 400.
  - `Link_WithoutPendingCookie_Returns400`.
  - `Cookies_AreHttpOnlyLax_AndSecureInProduction`, `Start_IsRateLimited` (11. istek 429).
  - `Logs_ContainNoSecrets` (`LogCapture`): kod, belge, e-posta ve `test-secret` loglarda geçmez.
- [ ] **Step 3: Testlerin düştüğünü gör.** `dotnet test backend/tests/Ritma.Api.Tests` → yeni testler başarısız.
- [ ] **Step 4: Uygula.** Rastgele değerler `RandomNumberGenerator` ile 32 bayt, base64url. `state` karşılaştırması `CryptographicOperations.FixedTimeEquals` ile. Çerezler `ritma.google` ve `ritma.google.link`, `Path=/api/auth/google`; içerik iki ayrı amaçlı `IDataProtector` ile şifrelenir ve bitiş zamanını `TimeProvider`'a göre içinde taşır. `callback`, `ritma.google` çerezini her sonuçta siler; `link` çerezi yalnızca başarıda siler. `iss` için `https://accounts.google.com` ve `accounts.google.com` kabul edilir. Google isteğinin süresi 10 saniyedir. Geçersiz denemelerin metni: `"Google ile giriş tamamlanamadı, lütfen tekrar deneyin."`. `.env.example`'a iki ayar örnek değerle ve dönüş adresi açıklamasıyla eklenir.
- [ ] **Step 5: Testlerin geçtiğini gör.** `dotnet test backend/Ritma.sln` → 0 başarısız.
- [ ] **Step 6: Korumaları boz ve gör.** `state`, `nonce`, `aud`, `iss`, `exp`, `email_verified` ve parola denetimleri tek tek geçici olarak kaldırılır; her birinde en az bir test düşmeli, sonra kod geri alınır.
- [ ] **Step 7: Commit (onayla).**

### Task 4: Sayfalar

**Files:**
- Create: `frontend/src/Ritma.Frontend/wwwroot/app/google.html`, `app/google.js`, `app/google-return.js`, `app/google-button.js`, `tests/google.test.html`
- Modify: `app/login.html`, `app/register.html`, `app/auth.js`, `css/app.css`, `frontend/tests/Ritma.Frontend.Tests/PageTests.cs`

**Interfaces:**
- Consumes: Task 3'ün HTTP uçları.
- Produces: `initGoogleButton(container, { get, post, go })` ve `runGoogleReturn(root, search, { get, post, go, cleanUrl })`; bağımlılıklar parametre olduğu için test sayfası sahtelerini verir.

- [ ] **Step 1: Başarısız testleri yaz**
  - `PageTests.Page_IsServed`: `/app/google.html` → `data-page="google"`; giriş ve kayıt sayfaları → `id="google-sign-in"`.
  - `google.test.html` (mevcut `shared.test.html` düzeninde, sonuç `id="summary"`): kapalıyken buton görünmez; açıkken `"Google ile devam et"` görünür ve tıklanınca dönen adrese gidilir; çift tıklama tek istek gönderir; `signedIn` → `/app/`; `passwordRequired` → e-postayı gösteren parola formu; yanlış parola hatası formda görünür ve form açık kalır; `error=access_denied` → `"Google ile giriş iptal edildi."` ve giriş bağlantısı, API'ye istek yok; parametresiz açılış → oturum varsa `/app/`, yoksa `/app/login.html`; `cleanUrl` API isteğinden önce çağrılır.
- [ ] **Step 2: Testlerin düştüğünü gör.** `dotnet test frontend/Ritma.Frontend.sln` → yeni satırlar başarısız.
- [ ] **Step 3: Uygula.** Buton mevcut `.button .button--ghost` sınıfını kullanır, altında `auth__divider` ile "ya da" yazar; kap özellik açık olana kadar `hidden` kalır. `/api/auth/google` hata verirse buton gizli kalır, parola formu çalışır. Google logosu eklenmez.
- [ ] **Step 4: Testlerin geçtiğini gör.** Frontend testleri 0 başarısız; başsız Edge'de `google.test.html` ve `shared.test.html` "N/N geçti". 1280 ve 360 piksel ekran görüntüleri incelenir.
- [ ] **Step 5: Commit (onayla).**

### Task 5: Gerçek Google hesabıyla deneme ve belgeler

**Files:**
- Create: `docs/deployment/google-sign-in.md`
- Modify: `CLAUDE.md`

- [ ] **Step 1: Kurulum rehberini yaz.** Google Cloud'da proje, izin ekranı (External, test kullanıcısı), "Web application" istemcisi, dönüş adresi `http://localhost:5030/app/google.html`, iki ayarın gizli değer dosyasına girilmesi. Canlı için gereken ek adımlar ayrı bölümde: Azure frontend adresinin dönüş adresi olarak eklenmesi, API uygulamasına `Google__ClientId` ve `Google__ClientSecret` girilmesi, izin ekranının yayına alınması. Ekran adları Google'ın güncel belgesinden doğrulanır.
- [ ] **Step 2: `CLAUDE.md`'yi güncelle.** Giriş yöntemleri, isteğe bağlı iki ayar, hesap bağlama kuralı, `google.test.html`.
- [ ] **Step 3: Bütün testleri çalıştır.** Backend ve frontend çözümleri, tarayıcı testleri ve `panel.e2e.html` (bellek modunda, 5098/5099).
- [ ] **Step 4: Kullanıcı dener.** Kullanıcı kurulumu yapar ve `http://localhost:5030` adresinde yeni hesap, mevcut hesaba bağlama ve vazgeçme durumlarını dener. Geliştirme API'si açılınca 004 betiği geliştirme veritabanına uygulanır; bu, başlatmadan önce kullanıcıya söylenir.
- [ ] **Step 5: Commit (onayla).** Push ve PR ayrı onayla. Merge canlıya yayın başlatır: 004 betiği canlı veritabanına uygulanır, Google ayarları girilene kadar buton canlıda görünmez.
