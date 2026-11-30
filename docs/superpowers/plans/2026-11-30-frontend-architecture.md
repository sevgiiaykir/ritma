# Ayrı Frontend Mimarisi Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Bütün sayfaları `Ritma.Frontend` sunar, `Ritma.Api` yalnızca API olarak çalışır.

**Architecture:** Mevcut HTML/CSS/JS dosyaları `frontend/src/Ritma.Frontend/wwwroot/` altına taşınır. `Ritma.Frontend`, `/api` isteklerini `HttpClient` tabanlı kendi proxy'siyle API'ye iletir. API, linkleri ayardan üretir; IP ve HTTPS bilgisini yalnızca güvenilen proxy'den kabul eder.

**Tech Stack:** C# / .NET 10, ASP.NET Core Minimal API, xUnit, saf HTML/CSS/JS

**Spec:** `docs/superpowers/specs/2026-11-30-frontend-architecture-design.md` (tam klasör ağacı da bu belgede)

## Global Constraints

- Yeni klasör, proje, çözüm, ad alanı ve test adlarında `frontend` / `Frontend` kullanılır; `Ritma.Web` gibi adlar kullanılmaz.
- npm, framework, TypeScript ve derleme aracı eklenmez. NuGet'ten yalnızca `Ritma.Api.Tests` içindeki dört test paketi, aynı sürümlerle kullanılır: `Microsoft.AspNetCore.Mvc.Testing` 10.0.15, `Microsoft.NET.Test.Sdk` 17.14.1, `xunit` 2.9.3, `xunit.runner.visualstudio` 3.1.4.
- `Ritma.Frontend` hiçbir backend projesine referans vermez. `Ritma.Core` değişmez.
- Sayfa yolları, görünüm, JS davranışı ve API sözleşmesi değişmez. Bu planda JS dosyaları yalnızca taşınır.
- HTML'de `<style>` etiketi ve `style` özelliği bulunmaz. `calendar.js` içindeki hesaplanan konum ve yükseklikler değişmez.
- Kullanıcının gördüğü metinler Türkçe, dosya ve sınıf adları İngilizcedir. Yeni renkler `:root` değişkeni olur.
- Frontend 5030, API 5028 portunu kullanır. Test sunucularında frontend 5098, API 5099 portunu kullanır.
- Proxy loglarında yol, sorgu, gövde, çerez, token ya da hata mesajının kendisi bulunmaz.
- **Commit, push, merge ve PR için her seferinde kullanıcıdan ayrı onay alınır.** Onay yoksa commit atılmaz, değişiklikler çalışma klasöründe kalır ve sonraki göreve geçilir. Planın onaylanması commit onayı değildir.
- Sunucular `CLAUDE.md` içindeki süreç doğrulama ve kapatma kurallarına göre durdurulur.

## Review Focus

1. Müşteri aramasındaki `ş`, `&`, `+` ya da `%2F` ve çift kodlanmış `%252e%252e`: API'ye değişmeden ulaşmalı, istek `/api` dışına çıkmamalı (Task 2).
2. Gövdesi olmayan 204 ve `HEAD` yanıtları ile `Content-Length` içermeyen parçalı (chunked) POST: hatasız iletilmeli (Task 2).
3. `/apix` ve `/api//evil.test/x`: ilki iletilmemeli, ikincisi yalnızca ayardaki API'ye gitmeli (Task 2).
4. API kapalıyken tanıtım ve giriş sayfaları açılmaya devam etmeli (Task 3).
5. IPv6 istemciler ve bağlantıda `::ffff:10.0.0.5` olarak görünen IPv4 proxy'ler: istek sınırı doğru IP ile çalışmalı (Task 2 ve 5).

---

### Task 1: Frontend projesi, sayfalar ve CSS düzeni

**Files:**
- Create: `frontend/.gitignore`, `frontend/Ritma.Frontend.sln`
- Create: `frontend/src/Ritma.Frontend/{Program.cs,Ritma.Frontend.csproj,appsettings.json,appsettings.Development.json,Properties/launchSettings.json}`
- Create: `frontend/src/Ritma.Frontend/wwwroot/tests/css/{e2e,unit}.css`
- Create: `frontend/tests/Ritma.Frontend.Tests/{Ritma.Frontend.Tests.csproj,FrontendFactory.cs,PageTests.cs}`
- Move: `web/*` → `frontend/src/Ritma.Frontend/wwwroot/` (CSS dosyaları Adım 4'teki yerlere)
- Modify: taşınan bütün HTML dosyaları, `backend/src/Ritma.Api/appsettings.json`
- Modify (geçici, Task 6'da kaldırılır): `backend/tests/Ritma.Api.Tests/{StaticFilesTests,DemoAndRoutingTests}.cs`

**Interfaces:**
- Produces: `public partial class Program` (frontend) ve `public class FrontendFactory : WebApplicationFactory<Program>`. Factory kurucusu `UseKestrel(0)` çağırır, ortam "Testing" olur. `protected virtual string? ApiBaseUrl => "http://127.0.0.1:1"` değeri boş değilse `UseSetting("Api:BaseUrl", ApiBaseUrl)` ile verilir. `public HttpClient NewClient()` yönlendirmeleri izlemez (`AllowAutoRedirect = false`) ve çerezleri saklamaz (`HandleCookies = false`).

- [ ] **Adım 1: Başlangıç durumunu doğrula**

Çalıştır: `dotnet test backend/Ritma.sln`. Beklenen: bütün testler geçer. Geçmezse dur ve kullanıcıya bildir.

- [ ] **Adım 2: Projeleri oluştur**

`dotnet new sln -n Ritma.Frontend -o frontend --format sln` komutunu kullan; .NET 10'da `--format sln` verilmezse `.slnx` oluşur. Uygulama projesi `Microsoft.NET.Sdk.Web`, `net10.0` kullanır; nullable ve implicit usings açıktır. Test projesi yukarıdaki dört paketi, `Xunit` global using'ini ve frontend projesine referansı içerir. İki projeyi de çözüme ekle. `frontend/.gitignore`, `backend/.gitignore` ile aynı olur. `launchSettings.json` içindeki tek `http` profili Development ortamını ve `http://localhost:5030` adresini kullanır, tarayıcı açmaz. `appsettings.json`, API'deki log düzeylerini içerir (`Default: Information`, `Microsoft.AspNetCore: Warning`). `appsettings.Development.json` içinde `Api:BaseUrl` değeri `http://localhost:5028` olur.

Uygulamanın `.csproj` dosyasına şunu ekle (çalıştığı geçici bir projede doğrulandı):

```xml
<ItemGroup>
  <Content Update="wwwroot/tests/**" CopyToPublishDirectory="Never" />
</ItemGroup>
```

`Program.cs` şimdilik yalnızca `WebApplication` oluşturup çalıştırır ve `public partial class Program;` içerir.

- [ ] **Adım 3: Başarısız olan testleri yaz (`PageTests.cs`)**

Testler `IClassFixture<FrontendFactory>` kullanır.

```csharp
[Theory]
[InlineData("/", "<h1 class=\"hero__title\">Ritma</h1>")]
[InlineData("/app/", "data-page=\"panel\"")]
[InlineData("/app/login.html", "/app/auth.js")]
[InlineData("/app/register.html", "/app/auth.js")]
[InlineData("/r/ayse-yilmaz", "data-page=\"booking\"")]
[InlineData("/r/iptal/abc_123-X", "data-page=\"cancel\"")]
public async Task Page_IsServed(string path, string marker)
// 200, MediaType "text/html", gövde marker içerir

[Theory]
[InlineData("/r/booking.js", "text/javascript")]
[InlineData("/css/app.css", "text/css")]
[InlineData("/css/booking.css", "text/css")]
[InlineData("/css/landing.css", "text/css")]
[InlineData("/css/theme.css", "text/css")]
[InlineData("/css/ui.css", "text/css")]
public async Task Asset_IsServed(string path, string mediaType) // 200 ve MediaType

[Theory]
[InlineData("/yok")]
[InlineData("/r/Buyuk_Harf")]
[InlineData("/Program.cs")]
[InlineData("/appsettings.json")]
public async Task UnknownPath_Returns404(string path)

[Fact]
public void Html_HasNoInlineCss()
// IWebHostEnvironment.WebRootPath altındaki en az bir *.html bulunur; hiçbirinde
// Regex(@"<style\b|\sstyle\s*=", IgnoreCase) eşleşmez

[Fact]
public void Html_LocalStylesheetsExist()
// Yerel her stylesheet href'i için File.Exists doğrudur; "/" ile başlayan WebRootPath'e,
// diğerleri HTML dosyasının klasörüne göre çözülür; http(s) adresleri atlanır.
// Her HTML dosyasında en az bir yerel stylesheet bulunur.
```

Çalıştır: `dotnet test frontend/Ritma.Frontend.sln`. Beklenen: sayfa, dosya ve HTML testleri başarısız olur.

- [ ] **Adım 4: Dosyaları taşı, CSS'i ayır**

`git mv` kullan. `app/`, `r/`, `shared/`, `tests/`, `index.html` ve `signup-form.js` aynı düzenle `wwwroot/` altına taşınır. CSS dosyalarının yeni yerleri:

| Eski | Yeni (`wwwroot/` altında) |
|---|---|
| `web/styles.css` | `css/landing.css` |
| `web/shared/theme.css` | `css/theme.css` |
| `web/shared/ui.css` | `css/ui.css` |
| `web/app/app.css` | `css/app.css` |
| `web/r/booking.css` | `css/booking.css` |

`<link>` sırasını koru. `index.html`, `css/theme.css` ve `css/landing.css` göreli yollarını kullanır. Diğer ürün sayfaları `/css/...` yollarını kullanır. `panel.e2e.html` stilleri `tests/css/e2e.css` dosyasına, diğer iki test sayfasının stilleri (`#fixtures` dahil) `tests/css/unit.css` dosyasına taşınır. Üç test sayfası CSS'ine `css/...` göreli yoluyla bağlanır. Test CSS'indeki renkler, değerleri değişmeden `:root` değişkeni olur. Test sayfalarındaki 5028 adreslerini 5030 yap. Eski `web/` klasörünün kalmadığını doğrula.

- [ ] **Adım 5: Sayfa rotalarını ekle (`Program.cs`)**

`UseDefaultFiles` ve `UseStaticFiles` ekle. API'deki iki `/r/...` rotasını regex kısıtları ve açıklamasıyla taşı. HTML'i `Results.File(app.Environment.WebRootFileProvider.GetFileInfo(path).PhysicalPath!, "text/html; charset=utf-8")` ile sun.

- [ ] **Adım 6: API'yi ara adımda çalışır durumda tut**

API `appsettings.json` içindeki `Web:RootPath` değerini `../../../frontend/src/Ritma.Frontend/wwwroot` yap. API testlerindeki `/shared/theme.css` yolunu `/css/theme.css`, `/r/booking.css` yolunu `/css/booking.css` ile değiştir.

- [ ] **Adım 7: Testleri çalıştır**

Çalıştır: `dotnet test frontend/Ritma.Frontend.sln` ve `dotnet test backend/Ritma.sln`. Beklenen: ikisinde de bütün testler geçer.

`signup-form.test.html` dosyasını `CLAUDE.md` içindeki başsız Edge komutuyla, `file:///` adresinden çalıştır. Beklenen: `8/8 geçti`.

- [ ] **Adım 8: Commit için onay iste**

Önerilen mesaj: `refactor(frontend): sayfalar ayrı frontend projesine taşındı`

---

### Task 2: API proxy'si

**Files:**
- Create: `frontend/src/Ritma.Frontend/Configuration/BaseUrl.cs`, `frontend/src/Ritma.Frontend/Proxy/{ApiProxy,ProxyProblems}.cs`
- Create: `frontend/tests/Ritma.Frontend.Tests/{FakeApi,ProxyTests,ConfigurationTests}.cs`
- Modify: `frontend/src/Ritma.Frontend/Program.cs`, `frontend/tests/Ritma.Frontend.Tests/FrontendFactory.cs`

**Interfaces:**
- Consumes: Task 1'deki `FrontendFactory`.
- Produces:
  - `public static Uri BaseUrl.Read(IConfiguration config, string key)`. Geçersiz değerde iletisi `key` içeren `InvalidOperationException` fırlatır.
  - `public sealed record ApiProxyOptions(Uri BaseUrl, TimeSpan HeaderTimeout)`
  - `public sealed class ApiProxy(HttpClient client, ApiProxyOptions options, ILogger<ApiProxy> logger)`; `public static HttpClient CreateClient()` ve `public Task ForwardAsync(HttpContext context)`. Üç tür de (`ApiProxy`, `ApiProxyOptions` ve aşağıdaki `ProxyProblems`) `Ritma.Frontend.Proxy` ad alanındadır; ilk ikisi `ApiProxy.cs` içindedir.
  - `public static Task ProxyProblems.WriteAsync(HttpContext context, int status, string title)`; türü tam olarak `application/problem+json` olan `{ title, status }` gövdesi yazar.
  - `public sealed class FakeApi : IAsyncDisposable`: `public static Task<FakeApi> StartAsync(RequestDelegate handler)` ile `http://127.0.0.1:0` üzerinde Kestrel başlatır, `public string BaseUrl { get; }` gerçek adresi verir. Başlamadan önce kendi loglarını kapatır.
  - `FrontendFactory(string? apiBaseUrl, TimeSpan? headerTimeout = null)` kurucusu; parametresiz kurucu varsayılan adresi kullanmaya devam eder. `headerTimeout` verilirse test, DI'daki `ApiProxyOptions` kaydını bu süreyle değiştirir.

- [ ] **Adım 1: Ayar testlerini yaz (`ConfigurationTests.cs`)**

```csharp
[Theory]
[InlineData(null)]
[InlineData("")]
[InlineData("localhost:5028")]
[InlineData("ftp://api.test")]
[InlineData("http://user:pass@api.test")]
[InlineData("http://api.test/path")]
[InlineData("http://api.test?x=1")]
[InlineData("http://api.test/#x")]
public void BaseUrl_Invalid_Throws(string? value)
// BaseUrl.Read(config, "Api:BaseUrl") → InvalidOperationException, ileti "Api:BaseUrl" içerir

[Theory]
[InlineData("http://localhost:5028")]
[InlineData("https://api.test/")]
public void BaseUrl_Valid_ReturnsOrigin(string value)
// GetLeftPart(UriPartial.Authority) == value.TrimEnd('/')

[Fact]
public void App_WithoutApiBaseUrl_DoesNotStart()
// new FrontendFactory(apiBaseUrl: null) ile StartServer() çağrısı hata verir;
// hata zincirindeki bir ileti "Api:BaseUrl" içerir
```

- [ ] **Adım 2: Proxy testlerini yaz (`ProxyTests.cs`)**

```csharp
[Theory]
[InlineData("/api/clients?query=%C5%9Fule%26a%2Bb")]
[InlineData("/api/a%2Fb")]
[InlineData("/api/%252e%252e/x")]
[InlineData("/api//evil.test/x")]
public async Task Target_IsForwardedExactly(string target)
// FakeApi'nin gördüğü IHttpRequestFeature.RawTarget == target; tam olarak 1 istek

[Theory]
[InlineData("/apix")]
[InlineData("/r/api")]
public async Task NonApiPath_IsNotForwarded(string path) // FakeApi 0 istek görür

[Theory]
[InlineData("GET")] [InlineData("POST")] [InlineData("PUT")] [InlineData("DELETE")] [InlineData("HEAD")]
public async Task Method_IsPreserved(string method)

[Fact] public async Task Post_PreservesBodyStatusAndProblemBody()
// Gövde {"ad":"Şule"} aynen ulaşır; 409, application/problem+json ve yanıt gövdesi aynen döner

[Fact] public async Task ChunkedPost_IsForwarded()
// Content-Length içermeyen istekte (TransferEncodingChunked = true) gövde aynen ulaşır

[Theory]
[InlineData("application/json")]
[InlineData("text/plain")]
[InlineData(null)]
public async Task EmptyPost_PreservesContentType(string? contentType)
// API aynı Content-Type değerini görür; null ise başlık yoktur

[Fact] public async Task NoContent_IsForwarded() // 204 ve boş gövde

[Fact] public async Task OnlyAllowedHeaders_AreForwarded()
// İstek: Accept ve Cookie ulaşır; Authorization, Forwarded, X-Test ve X-Forwarded-Host ulaşmaz.
// Yanıt: Content-Type, Cache-Control, Pragma, Expires, Retry-After ve Allow döner;
// X-Internal ve Location dönmez.

[Fact] public async Task SetCookies_StaySeparate_AndDoNotLeak()
// API a=1 ve b=2 çerezlerini iki ayrı Set-Cookie ile döndürür: yanıtta tam olarak iki ayrı değer vardır.
// Ardından başka bir istemcinin çerezsiz isteğinde API Cookie başlığı görmez.

[Fact] public async Task Redirect_IsNotFollowed() // 302 döner; API tam olarak 1 istek görür

[Fact] public async Task SpoofedForwardedHeaders_AreReplaced()
// İstemci X-Forwarded-For: 1.2.3.4 ve X-Forwarded-Proto: https gönderir;
// API tam olarak "127.0.0.1" ve "http" görür

[Fact] public async Task ForwardAsync_UsesConnectionIpv6AndScheme()
// ApiProxy doğrudan çağrılır: DefaultHttpContext, RemoteIp 2001:db8::1, Scheme https,
// Method GET, RawTarget "/api/x"; HttpMessageHandler "2001:db8::1" ve "https" görür

[Fact] public async Task ForwardAsync_NonOriginTarget_Returns400()
// RawTarget "http://evil.test/api/x": handler çağrılmaz; 400 ve "Geçersiz istek adresi."
```

Çalıştır: `dotnet test frontend/Ritma.Frontend.sln`. Beklenen: yeni türler henüz olmadığı için derleme hatası.

- [ ] **Adım 3: `BaseUrl`, `ProxyProblems` ve `FakeApi` türlerini yaz**

İmzalar Interfaces bölümündedir. `BaseUrl`, yalnızca mutlak `http`/`https` adreslerini kabul eder; kullanıcı bilgisi, sorgu ya da parça içeren veya yolu `/` dışında olan adresleri reddeder.

- [ ] **Adım 4: `ApiProxy` sınıfını yaz**

`CreateClient()` ortak bir `SocketsHttpHandler` kullanır: `UseCookies`, `AllowAutoRedirect` ve `UseProxy` kapalı, `AutomaticDecompression = None`, `PooledConnectionLifetime` 2 dakikadır. İstemcinin `Timeout` değeri `InfiniteTimeSpan` olur; süre sınırını Task 3 ekler. `IHttpClientFactory` kullanılmaz, bu yüzden onun istek logları oluşmaz.

Adres aşağıdaki gibi kurulur. `Request.Path` ya da `PathString.ToUriComponent()` kullanma; bunlar `%252e%252e` içeren isteği `/api` dışına çıkarıyor:

```csharp
var target = context.Features.Get<IHttpRequestFeature>()!.RawTarget;
// target "/" ile başlamıyorsa 400 ve "Geçersiz istek adresi."
var uriOptions = new UriCreationOptions { DangerousDisablePathAndQueryCanonicalization = true };
Uri.TryCreate(options.BaseUrl.GetLeftPart(UriPartial.Authority) + target, uriOptions, out var uri);
// başarısızsa aynı 400 yanıtı
```

- İstek ve yanıt başlıklarında yalnızca spec'teki izin listeleri kullanılır. Değerler `TryAddWithoutValidation` ile eklenir, `Set-Cookie` değerleri birleştirilmez. Yanıtta hem `response.Headers` hem `response.Content.Headers` okunur.
- `IHttpRequestBodyDetectionFeature.CanHaveBody` doğruysa `StreamContent(context.Request.Body)` kullanılır, `Content-Length` varsa aktarılır. Gövde yoksa ama `Content-Type` varsa bu başlığı taşıyan boş bir içerik kullanılır. DI dışındaki testlerde bu özellik bulunmayabilir; bu durumda gövde yok sayılır.
- `X-Forwarded-For`, `Connection.RemoteIpAddress` değerinden yazılır; IPv4-mapped adres önce IPv4'e çevrilir, adres yoksa başlık eklenmez. `X-Forwarded-Proto`, `Request.Scheme` değeridir.
- `SendAsync`, `ResponseHeadersRead` ve `RequestAborted` ile çağrılır. Durum kodu ve izin verilen başlıklardan sonra gövde akış olarak kopyalanır. `HEAD`, 204 ve 304 yanıtlarında gövde kopyalanmaz.

- [ ] **Adım 5: Proxy'yi `Program.cs` içinde bağla**

`ApiProxyOptions(BaseUrl.Read(builder.Configuration, "Api:BaseUrl"), TimeSpan.FromSeconds(30))`, `ApiProxy.CreateClient()` ve `ApiProxy` singleton olarak kaydedilir. Adres, uygulama başlamadan okunur. `app.Map("/api/{**rest}", (HttpContext context, ApiProxy proxy) => proxy.ForwardAsync(context))` bütün HTTP metotlarını ve yalnızca `/api` ile altını kapsar.

- [ ] **Adım 6: Testleri çalıştır**

Çalıştır: `dotnet test frontend/Ritma.Frontend.sln`. Beklenen: bütün testler geçer.

- [ ] **Adım 7: Commit için onay iste**

Önerilen mesaj: `feat(frontend): API istekleri için proxy eklendi`

---

### Task 3: Proxy hataları, zaman aşımı ve loglar

**Files:**
- Create: `frontend/tests/Ritma.Frontend.Tests/ProxyErrorTests.cs`
- Modify: `frontend/src/Ritma.Frontend/Proxy/ApiProxy.cs`

**Interfaces:**
- Consumes: Task 2'deki `ApiProxy`, `ApiProxyOptions`, `ProxyProblems`, `FakeApi` ve `FrontendFactory(apiBaseUrl, headerTimeout)`.
- Produces: Yeni genel tür ya da metot yok. `ForwardAsync` bütün proxy hatalarını kendisi ele alır.

- [ ] **Adım 1: Başarısız olan testleri yaz**

Zaman aşımı testlerinde `headerTimeout` 200 ms olur. Olayları beklerken sabit gecikme yerine en fazla 5 saniye süren `TaskCompletionSource` kullanılır. Log testleri, bütün kategorileri `Trace` düzeyinden toplayan bir `ILoggerProvider` kullanır.

```csharp
[Fact] public async Task Unreachable_Returns502_AndPagesStillWork()
// http://127.0.0.1:1: 502, application/problem+json, status 502, title:
// "Sunucuya şu an ulaşılamıyor. İşlem tamamlanmış olabilir, tekrar denemeden önce kontrol edin."
// Aynı sunucuda "/" ve "/app/login.html" 200 döner

[Fact] public async Task PostConnectionLost_Returns502_AndIsSentOnce()
// FakeApi gövdeyi okuyup yanıt vermeden Abort eder: 502 ve 1 istek

[Fact] public async Task PostTimeout_Returns504_AndIsSentOnce()
// FakeApi gövdeyi okuyup yanıt vermez: 504, 1 istek ve title:
// "Sunucu zamanında yanıt vermedi. İşlem tamamlanmış olabilir, tekrar denemeden önce kontrol edin."

[Fact] public async Task SlowBodyAfterHeaders_IsNotTimedOut()
// FakeApi başlıkları hemen gönderir, gövdeyi 400 ms sonra tamamlar: 200 ve gövdenin tamamı

[Fact] public async Task ClientCancel_CancelsApiRequest()
// İstemci iptal edince FakeApi'nin RequestAborted belirteci iptal olur; hata logu oluşmaz

[Fact] public async Task TruncatedResponse_AbortsClient()
// FakeApi Content-Length: 100 ile 5 bayt gönderip Abort eder; istemci gövdeyi okurken hata alır,
// okunan içerikte "title" bulunmaz

[Fact] public async Task ErrorLogs_ContainNoRequestData()
// POST /api/public/bookings/GIZLI-TOKEN/cancel?query=GIZLI-AD,
// Cookie: ritma.auth=GIZLI-CEREZ, gövde GIZLI-GOVDE; API'ye ulaşılamaz.
// "Ritma.Frontend.Proxy.ApiProxy" kategorisinde en az bir kayıt vardır ve "POST" içerir.
// Bu kategorideki ileti, Exception ve yapılandırılmış değerlerde "GIZLI" yoktur;
// hiçbir kaydın Exception değeri dolu değildir.
// "System.Net.Http.HttpClient" ile başlayan kategoride kayıt yoktur.
```

Çalıştır: `dotnet test frontend/Ritma.Frontend.sln --filter FullyQualifiedName~ProxyErrorTests`. Beklenen: 502, 504 ve log testleri başarısız olur. İptal, yavaş gövde ya da yarıda kesilen yanıt testleri mevcut akışla geçebilir; bunlar bu davranışları korur.

- [ ] **Adım 2: Hata davranışını `ForwardAsync` içine ekle**

- `RequestAborted` ile bağlı bir `CancellationTokenSource`, `HeaderTimeout` sonunda iptal olur. Başlıklar gelince `CancelAfter(Timeout.InfiniteTimeSpan)` çağrılır; gövde yalnızca `RequestAborted` ile kopyalanır.
- Önce istemcinin iptali kontrol edilir. Bu durumda yanıt ve log yazılmaz.
- Başlıklardan önce süre dolarsa 504, `HttpRequestException` ya da `IOException` olursa 502 yazılır.
- Yanıt gövdesi kopyalanırken `HttpRequestException` ya da `IOException` olursa yanıt başlamışsa `context.Abort()` çağrılır; başlamamışsa aktarılan başlıklar temizlenip 502 yazılır.
- Log yalnızca bilinen HTTP metodunu (`GET`, `POST`, `PUT`, `DELETE`, `HEAD`, `OPTIONS`, `PATCH`; diğerlerinde `OTHER`) ve hata türünün adını içerir. `Exception` nesnesi logger'a verilmez.

- [ ] **Adım 3: Testleri çalıştır**

Çalıştır: `dotnet test frontend/Ritma.Frontend.sln`. Beklenen: bütün testler geçer.

- [ ] **Adım 4: Commit için onay iste**

Önerilen mesaj: `feat(frontend): proxy hataları güvenli biçimde ele alınıyor`

---

### Task 4: API linklerini frontend adresinden üret

**Files:**
- Create: `backend/src/Ritma.Api/Configuration/BaseUrl.cs`, `backend/src/Ritma.Api/Http/FrontendLinks.cs`
- Create: `backend/tests/Ritma.Api.Tests/{FrontendLinkTests,ConfigurationTests}.cs`
- Modify: `backend/src/Ritma.Api/Program.cs`, `backend/src/Ritma.Api/Features/{PublicEndpoints,SettingsEndpoints}.cs`, `backend/src/Ritma.Api/appsettings.Development.json`, `backend/tests/Ritma.Api.Tests/RitmaFactory.cs`

**Interfaces:**
- Produces: `public static Uri BaseUrl.Read(IConfiguration config, string key)` (`Ritma.Api.Configuration`; Task 2'deki kurallarla aynı, frontend'e referans yok). `public sealed class FrontendLinks(Uri baseUrl)` (`Ritma.Api.Http`): `string Booking(string slug)` ve `string Cancel(string token)`. `RitmaFactory` içinde `protected virtual string? FrontendBaseUrl => "https://frontend.test/"`; değer boş değilse `Frontend:BaseUrl` olarak verilir.

- [ ] **Adım 1: Başarısız olan testleri yaz**

`ConfigurationTests.cs`: Task 2, Adım 1'deki sekiz geçersiz ve iki geçerli adres, API'nin `BaseUrl` sınıfı ve `Frontend:BaseUrl` anahtarıyla test edilir. Ayrıca `App_WithoutFrontendBaseUrl_DoesNotStart`, `FrontendBaseUrl => null` olan bir factory ile `CreateClient()` çağrısının hata verdiğini ve hata zincirinde `Frontend:BaseUrl` geçtiğini doğrular.

```csharp
// FrontendLinkTests.cs; her istekte Host: api.internal:5028 kullanılır
[Fact] public async Task BookingUrl_UsesFrontendUrl()
// GET ve PUT /api/settings: bookingUrl == $"https://frontend.test/r/{slug}"

[Fact] public async Task CancelUrl_UsesFrontendUrl()
// Uygun bir saate rezervasyon: cancelUrl,
// ^https://frontend\.test/r/iptal/[A-Za-z0-9_-]{43}$ ile eşleşir
```

Çalıştır: `dotnet test backend/Ritma.sln`. Beklenen: `BaseUrl` henüz olmadığı için derleme hatası.

- [ ] **Adım 2: Link üretimini uygula**

`FrontendLinks`, `BaseUrl.Read(builder.Configuration, "Frontend:BaseUrl")` sonucuyla singleton olarak kaydedilir; ayar uygulama başlamadan okunur. `FrontendLinks`, `GetLeftPart(UriPartial.Authority)` sonucuna `/r/{slug}` ya da `/r/iptal/{token}` ekler. İki uç nokta dosyasındaki `Request.Scheme`/`Request.Host` kullanımı ve `SettingsEndpoints.BookingUrl` kaldırılır. Development değeri `http://localhost:5030` olur, `appsettings.json` dosyasına varsayılan adres yazılmaz.

- [ ] **Adım 3: Testleri çalıştır**

Çalıştır: `dotnet test backend/Ritma.sln`. Beklenen: bütün testler geçer.

- [ ] **Adım 4: Commit için onay iste**

Önerilen mesaj: `feat(api): rezervasyon ve iptal linkleri frontend adresini kullanıyor`

---

### Task 5: API'de güvenilen proxy bilgisi

**Files:**
- Create: `backend/src/Ritma.Api/Http/ForwardedHeadersSetup.cs`, `backend/tests/Ritma.Api.Tests/ForwardedHeadersTests.cs`
- Modify: `backend/src/Ritma.Api/Program.cs`, `backend/tests/Ritma.Api.Tests/ConfigurationTests.cs`

**Interfaces:**
- Consumes: `RitmaFactory` ve `TestClient` yardımcıları.
- Produces: `public static IServiceCollection AddRitmaForwardedHeaders(this IServiceCollection services, IConfiguration config)`. Geçersiz IP'de uygulama başlamadan, iletisi `ForwardedHeaders:KnownProxies` içeren `InvalidOperationException` fırlatır.

- [ ] **Adım 1: Başarısız olan testleri yaz**

Test factory'si `PermitPerMinute => 1` kullanır ve `ForwardedHeaders:KnownProxies:0` ayarını `10.0.0.5` yapar. Bir `IStartupFilter`, uygulamanın diğer middleware'lerinden önce `Connection.RemoteIpAddress` değerini testte seçilen IP'ye ayarlar. Testler sınırı paylaşmasın diye her test kendi factory'sini oluşturur. Sınır testlerinde hatalı bilgilerle `/api/auth/login` çağrılır: sınır dolmadıysa 401, dolduysa 429 döner.

```csharp
[Theory]
[InlineData("127.0.0.1")]
[InlineData("::1")]
[InlineData("10.0.0.5")]
[InlineData("::ffff:10.0.0.5")]
public async Task TrustedProxy_UsesForwardedIpForRateLimit(string proxyIp)
// XFF 203.0.113.1 → 401, 203.0.113.2 → 401, yeniden 203.0.113.1 → 429

[Fact] public async Task TrustedProxy_SupportsIpv6Clients()
// XFF 2001:db8::1 → 401, 2001:db8::2 → 401, yeniden 2001:db8::1 → 429

[Fact] public async Task UntrustedSource_CannotSpoofIp()
// Kaynak 10.0.0.6: XFF 203.0.113.1 → 401, 203.0.113.2 → 429

[Fact] public async Task OnlyLastProxyHop_IsUsed()
// Kaynak 127.0.0.1: XFF "203.0.113.1, 198.51.100.9" → 401;
// "203.0.113.2, 198.51.100.9" → 429

[Theory]
[InlineData("127.0.0.1", true)]
[InlineData("10.0.0.6", false)]
public async Task HttpsProto_SetsSecureCookieOnlyWhenTrusted(string sourceIp, bool secure)
// Her durumda X-Forwarded-For: 203.0.113.1 ve X-Forwarded-Proto: https ile başarılı kayıt;
// ritma.auth Set-Cookie değerinde "; secure" (harf duyarsız) bulunması == secure
```

`ConfigurationTests.cs` dosyasına `InvalidKnownProxy_DoesNotStart` ekle: `ForwardedHeaders:KnownProxies:0` değeri `proxy.local` olunca `CreateClient()` hata verir ve hata zincirinde `ForwardedHeaders:KnownProxies` geçer.

Çalıştır: `dotnet test backend/Ritma.sln`. Beklenen: güvenilen proxy, güvenilen HTTPS ve geçersiz IP testleri başarısız olur. Güvenilmeyen kaynak testleri ve `OnlyLastProxyHop_IsUsed` geçebilir; bunlar değişiklikten sonra bu davranışları korur.

- [ ] **Adım 2: Forwarded headers'ı uygula**

`ForwardedHeadersOptions` için `XForwardedFor | XForwardedProto` ve `ForwardLimit = 1` ayarlanır. ASP.NET Core'un varsayılan loopback güveni silinmez. Ayardaki IP'ler doğrulanıp `KnownProxies` listesine eklenir; doğrulama servis kaydı sırasında yapılır. `app.UseForwardedHeaders()` ilk middleware olur. `X-Forwarded-Host` işlenmez.

- [ ] **Adım 3: Testleri çalıştır**

Çalıştır: `dotnet test backend/Ritma.sln`. Beklenen: bütün testler geçer.

- [ ] **Adım 4: Commit için onay iste**

Önerilen mesaj: `feat(api): güvenilen proxy'den IP ve HTTPS bilgisi alınıyor`

---

### Task 6: API'den sayfa sunumunu kaldır

**Files:**
- Modify: `backend/src/Ritma.Api/Program.cs`, `backend/src/Ritma.Api/appsettings.json`, `backend/tests/Ritma.Api.Tests/DemoAndRoutingTests.cs`
- Delete: `backend/tests/Ritma.Api.Tests/StaticFilesTests.cs`

**Interfaces:**
- Consumes: Task 1'deki `PageTests` (silinen sayfa testlerinin karşılığı).
- Produces: API yalnızca `/api/...` yollarını sunar.

- [ ] **Adım 1: Başarısız olan testi yaz**

`StaticFilesTests.cs` dosyasını sil. `RoutingTests` içindeki sayfa ve dosya testlerini aşağıdakiyle değiştir. `Seed_NotInTesting` ve `UnknownApi_Returns404Json` kalır.

```csharp
[Theory]
[InlineData("/")]
[InlineData("/app/")]
[InlineData("/app/login.html")]
[InlineData("/r/ayse-yilmaz")]
[InlineData("/r/iptal/abc123")]
[InlineData("/css/theme.css")]
public async Task FrontendPath_Returns404(string path)
```

Çalıştır: `dotnet test backend/Ritma.sln --filter FullyQualifiedName~FrontendPath_Returns404`. Beklenen: 6 test de 200 aldığı için başarısız olur.

- [ ] **Adım 2: Sayfa sunumunu kaldır**

`Program.cs` içinden `webRoot`, `webFiles`, `UseDefaultFiles`, `UseStaticFiles`, iki `/r/...` rotası, `HtmlPage` ve kullanılmayan `using` kaldırılır. `appsettings.json` içinden `Web` bölümü kaldırılır.

- [ ] **Adım 3: Testleri çalıştır**

Çalıştır: `dotnet test backend/Ritma.sln` ve `dotnet test frontend/Ritma.Frontend.sln`. Beklenen: ikisinde de bütün testler geçer.

- [ ] **Adım 4: Commit için onay iste**

Önerilen mesaj: `refactor(api): sayfa sunumu kaldırıldı`

---

### Task 7: Uçtan uca doğrulama ve proje belgesi

**Files:**
- Modify: `CLAUDE.md`

**Interfaces:**
- Consumes: Önceki görevlerde tamamlanan iki uygulama.
- Produces: Doğrulanmış sistem ve güncel çalışma kuralları.

- [ ] **Adım 1: Test sunucularını başlat**

5098 ve 5099 portlarının boş olduğunu kontrol et. Portu kullanan başka bir süreç varsa onu kapatma, kullanıcıya bildir. İki komutu ayrı arka plan görevlerinde çalıştır:

```bash
ASPNETCORE_ENVIRONMENT=Development Frontend__BaseUrl=http://localhost:5098 dotnet run --project backend/src/Ritma.Api --no-launch-profile --urls http://localhost:5099
ASPNETCORE_ENVIRONMENT=Development Api__BaseUrl=http://localhost:5099 dotnet run --project frontend/src/Ritma.Frontend --no-launch-profile --urls http://localhost:5098
```

Çalıştır (`--retry` ile hazır olmalarını bekleyerek): `curl -s --retry 30 --retry-delay 1 --retry-connrefused -o /dev/null -w "%{http_code}\n" <adres>`. Beklenen: `http://localhost:5098/` → `200`, `http://localhost:5098/api/public/providers/demo-danisman` → `200`, `http://localhost:5099/` → `404`.

- [ ] **Adım 2: Tarayıcı testlerini çalıştır**

`CLAUDE.md` içindeki başsız Edge komutunu kullan. Her çalıştırmada `id="summary"` değerinde "N/N geçti" (iki sayı eşit) yazmalı ve `li.fail` bulunmamalıdır:
- `signup-form.test.html`: hem `file:///` hem `http://localhost:5098/tests/signup-form.test.html`
- `http://localhost:5098/tests/shared.test.html`
- `http://localhost:5098/tests/panel.e2e.html?suite=today,clients,calendar,booking&w=1280`
- Aynı E2E adresi, `w=360` ile

E2E için `--virtual-time-budget=60000` kullan. İstek sınırına takılmamak için iki E2E çalıştırması arasında bir dakika bekle. `today` grubu için 17:00–23:30 arasında 60 dakikalık boş bir aralık gerekir. "Failed to fetch" görülürse Edge'i `--enable-logging=stderr` ile çalıştırıp `net::ERR_…` kodunu kaydet. Yeniden deneme geçse bile ilk hatayı bildir, sorunu çözülmüş sayma.

- [ ] **Adım 3: Linkleri ve görünümü kontrol et**

5098 üzerinden demo hesabıyla giriş yap. `bookingUrl` değerinin `http://localhost:5098/r/demo-danisman` olduğunu doğrula. Bu sağlayıcıdan uygun bir saate rezervasyon yap, dönen `cancelUrl` değerinin `http://localhost:5098/r/iptal/` ile başladığını doğrula. İki sayfanın da 200 döndüğünü kontrol et, ardından test rezervasyonunu API üzerinden iptal et.

Tanıtım, giriş, kayıt, rezervasyon ve iptal sayfalarının 1280 ve 360 piksel ekran görüntülerini geçici klasöre kaydedip incele. Panelin dört sekmesini de E2E sırasında iki genişlikte kontrol et. Stiller yüklenmeli, sayfalar yatay taşmamalıdır. Görünüm ve klavye kullanımı değişmemelidir. Ekran görüntüleri depoya eklenmez.

- [ ] **Adım 4: Yayın çıktısını kontrol et**

Çıktıyı oturumun geçici klasörüne al: `dotnet publish frontend/src/Ritma.Frontend -c Release -o <geçici-klasör>/frontend-publish`. Beklenen: `wwwroot/index.html` ve `wwwroot/css/` altındaki beş CSS dosyası vardır, `wwwroot/tests/` yoktur.

- [ ] **Adım 5: Test sunucularını durdur**

`CLAUDE.md` kurallarını uygula. Süreç adları `Ritma.Api.exe` ve `Ritma.Frontend.exe` olmalıdır. Yalnızca PID, komut satırı ve port bilgisi eşleşen bu iki süreci durdur.

- [ ] **Adım 6: `CLAUDE.md` dosyasını güncelle**

- **Yapı:** `web/` yerine `frontend/`, `Ritma.Frontend`, `wwwroot/css/` ve `frontend/tests/` yazılır. API'nin sayfa sunmadığı belirtilir. "Web" başlıkları ve proje parçası adı "Frontend" olur.
- **Çalıştırma ve test:** İki sunuculu çalıştırma, iki .NET test komutu, 5030/5028 ve 5098/5099 portları, yeni tarayıcı testi yolları, zorunlu iki adres ayarı ve iki süreç adı yazılır. `Web:RootPath` ve eski tek sunucu bilgisi kaldırılır. İstek logunun yol ve sorguları gösterdiği, bu yüzden iptal anahtarı ya da arama metni içerebileceği not edilir.
- **Proxy:** Ham yol kuralı, izin verilen başlık listeleri, otomatik tekrar yapılmaması, log kuralı ve `ForwardedHeaders:KnownProxies` ayarı yazılır.
- **CSS:** HTML'de `<style>` ve `style` kullanılmaması, ürün CSS'inin `wwwroot/css/` içinde bulunması, test CSS'inin yayınlanmaması ve takvimdeki hesaplanan değerler yazılır. Tema dosyalarının yolları güncellenir.
- **Değişmeyenler:** Framework, npm, NuGet, Git ve bilinen E2E sorunu hakkındaki kurallar korunur.

- [ ] **Adım 7: Son kontrol**

Çalıştır: `dotnet test backend/Ritma.sln`, `dotnet test frontend/Ritma.Frontend.sln`, `git diff --check` ve `git status --short`. Beklenen: bütün testler geçer, boşluk hatası yoktur, `bin/`, `obj/` ya da geçici dosya listelenmez.

Çalıştır: `git grep -nE "Ritma\.Web|Web:RootPath|web/(app|r|shared|tests|index|styles)" -- CLAUDE.md backend frontend`. Beklenen: sonuç yok (çıkış kodu 1). Henüz Git'e eklenmemiş dosyalar için aynı aramayı `--untracked` seçeneğiyle de çalıştır.

- [ ] **Adım 8: Commit için onay iste**

Önerilen mesaj: `docs: frontend mimarisi ve çalışma komutları güncellendi`

Push, merge ve PR bu planın parçası değildir. Kullanıcı isterse her biri için ayrıca onay alınır.
