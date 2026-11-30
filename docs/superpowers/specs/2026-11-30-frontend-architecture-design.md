# Ayrı frontend mimarisi (Ritma.Frontend): tasarım

Tarih: 2026-11-30
Durum: Onaylandı

## Amaç ve neden

Kullanıcının isteği: tanıtım, giriş/kayıt, panel, rezervasyon ve iptal dahil bütün sayfaları frontend sunsun, mimari buna göre güncellensin.

Bugün `Ritma.Api` hem JSON API'yi hem `web/` klasörünü sunuyor. Bu değişiklikten sonra sayfaları ayrı çalışan `Ritma.Frontend` sunacak, `Ritma.Api` yalnızca API olacak. Frontend daha sonra bu yapı üzerinde geliştirilecek.

## Hedefler

- Bütün sayfaları ve statik dosyaları yalnızca `Ritma.Frontend` sunar.
- `Ritma.Api` yalnızca `/api/...` isteklerine yanıt verir, sayfa dosyalarını bilmez.
- Tarayıcı yalnızca `Ritma.Frontend` adresine bağlanır. `Ritma.Frontend`, `/api` isteklerini `Ritma.Api`'ye iletir.
- Sayfa adresleri (yollar), görünüm ve kullanıcı akışları değişmez.
- Giriş, CSRF koruması, IP başına istek sınırı, rezervasyon linkleri ve iptal linkleri doğru çalışmaya devam eder.
- İki uygulama ayrı ayrı derlenir, test edilir ve başlatılır.

## Hedef olmayanlar

- Görsel yenileme, yeni ekran, yeni özellik ya da mevcut JavaScript'in yeniden düzenlenmesi. Bunlar bu değişiklikten sonra ayrı ele alınır.
- Framework, TypeScript, npm, derleme aracı ya da yeni NuGet paketi.
- Canlıya alma, gerçek veritabanı, mobil uygulama ve mobil için token ile giriş.
- Genel amaçlı proxy. WebSocket, SSE ve yük dengeleme desteklenmez.

## Başarısızlık sayılır

- API'nin sayfa ya da statik dosya sunmaya devam etmesi.
- Rezervasyon ya da iptal linkinin API adresini göstermesi.
- Bütün kullanıcıların tek bir istek sınırını paylaşması ya da istemcinin sahte bir başlıkla sınırı aşabilmesi.
- Giriş çerezinin kaybolması ya da HTTPS'te `Secure` olmaması.
- Proxy'nin bir yazma isteğini kendiliğinden tekrar göndermesi.
- İptal anahtarlarının ya da müşteri arama metinlerinin proxy loglarına yazılması.

## Yaklaşımlar

### Frontend teknolojisi

| Yaklaşım | Artısı | Eksisi |
|---|---|---|
| React + TypeScript + Vite | Bileşen yapısı, tip denetimi; canlıda Node gerekmez | Sayfaların çoğu yeniden yazılır; Node, npm ve kural değişikliği gerekir |
| Next.js | Sayfaları sunucuda üretebilir | Bu düzende canlıda ayrıca Node sunucusu gerekir; panel için faydası az |
| **Mevcut HTML/CSS/JS + ayrı .NET sunucusu** | En az değişiklik; mevcut sayfalar korunur; Node gerekmez | Arayüz kodunun yapısı aynı kalır; API proxy'si gerekir |

Claude, frontend'in büyüyeceğini düşünerek React + TypeScript + Vite önerdi. **Kullanıcı üçüncü yaklaşımı seçti.** Bu yaklaşım ayrımı en az değişiklikle sağlar ve mevcut frontend kurallarını korur.

### API proxy'si

| Yaklaşım | Artısı | Eksisi |
|---|---|---|
| YARP | Olgun bir çözüm, daha az özel kod | NuGet kuralına istisna gerekir |
| **`HttpClient` ile kendi proxy'miz** | Yeni paket gerekmez | Başlıklar, çerezler, hatalar ve iptaller için kendi kodumuz ve testlerimiz gerekir |

Claude YARP önerdi. **Kullanıcı kendi proxy'mizi seçti.** NuGet kuralı değişmez. Proxy yalnızca Ritma API'sinin ihtiyaçlarını karşılar.

Tarayıcının API'ye doğrudan bağlanması (CORS) tercih edilmedi. Bunun için çerez, izin verilen adres ve istemci ayarları değişirdi. Proxy ile tarayıcı için her şey tek adreste kalır.

## Kısıtlar

- C# / .NET 10 ve ASP.NET Core'un kendi parçaları kullanılır. Yalnızca `CLAUDE.md` içindeki test paketlerine izin vardır.
- Frontend sayfaları saf HTML, CSS ve JavaScript olarak kalır. Kullanıcının isteğiyle CSS, HTML dışında tanımlanır.
- `signup-form.js` klasik script olarak, tanıtım sayfası da diskten açılabilir durumda kalır.
- Dosya ve sınıf adları İngilizce, kullanıcının gördüğü metinler Türkçedir.
- Commit, push, merge ve PR için kullanıcıdan ayrı ayrı onay alınır.

## Mimari

```
Tarayıcı
   │
   ▼
Ritma.Frontend  http://localhost:5030
   ├─ /, /app/, /r/{slug}, /r/iptal/{token}, CSS ve JS
   └─ /api/*  ──────────►  Ritma.Api  http://localhost:5028
                              └─ Core ve Infrastructure
```

`Ritma.Frontend`, `Ritma.Core`, `Ritma.Infrastructure` ya da `Ritma.Api` projelerine referans vermez. İki uygulama yalnızca HTTP üzerinden konuşur. Mobil uygulama ileride API'ye doğrudan bağlanabilir.

### Depo yapısı

`[yeni]` yeni dosya ya da klasör, `[değişir]` içeriği değişen dosya, `[taşınır]` yeri değişen dosya demektir. İşaretsiz dosyalara dokunulmaz. `bin/`, `obj/`, `.git/` ve araçların yerel klasörleri gösterilmez.

```
Ritma/
├── .gitignore
├── CLAUDE.md                                        [değişir]
├── backend/
│   ├── .gitignore
│   ├── Ritma.http
│   ├── Ritma.sln
│   ├── src/
│   │   ├── Ritma.Api/                               yalnızca API
│   │   │   ├── Auth/
│   │   │   │   ├── AspNetPasswordHasher.cs
│   │   │   │   └── CurrentProvider.cs
│   │   │   ├── Configuration/                       [yeni]
│   │   │   │   └── BaseUrl.cs                       [yeni] adres ayarını doğrular
│   │   │   ├── Features/
│   │   │   │   ├── AppointmentEndpoints.cs
│   │   │   │   ├── AuthEndpoints.cs
│   │   │   │   ├── ClientEndpoints.cs
│   │   │   │   ├── PublicEndpoints.cs               [değişir]
│   │   │   │   └── SettingsEndpoints.cs             [değişir]
│   │   │   ├── Http/
│   │   │   │   ├── ForwardedHeadersSetup.cs         [yeni] güvenilen proxy ayarı
│   │   │   │   ├── FrontendLinks.cs                 [yeni] rezervasyon ve iptal linkleri
│   │   │   │   ├── InputParsing.cs
│   │   │   │   ├── JsonOnlyMiddleware.cs
│   │   │   │   ├── Problems.cs
│   │   │   │   └── RateLimits.cs
│   │   │   ├── Properties/
│   │   │   │   └── launchSettings.json
│   │   │   ├── Program.cs                           [değişir]
│   │   │   ├── Ritma.Api.csproj
│   │   │   ├── appsettings.Development.json         [değişir]
│   │   │   └── appsettings.json                     [değişir]
│   │   ├── Ritma.Core/
│   │   │   ├── Data/
│   │   │   │   └── Stores.cs
│   │   │   ├── Model/
│   │   │   │   ├── Entities.cs
│   │   │   │   ├── Enums.cs
│   │   │   │   └── WorkingHours.cs
│   │   │   ├── Scheduling/
│   │   │   │   ├── AppointmentRules.cs
│   │   │   │   └── SlotCalculator.cs
│   │   │   ├── Services/
│   │   │   │   ├── AppointmentService.cs
│   │   │   │   ├── BookingService.cs
│   │   │   │   ├── ClientService.cs
│   │   │   │   ├── ProviderService.cs
│   │   │   │   ├── Result.cs
│   │   │   │   ├── Scheduling.cs
│   │   │   │   └── Validation.cs
│   │   │   ├── Text/
│   │   │   │   ├── PhoneNumber.cs
│   │   │   │   ├── SlugGenerator.cs
│   │   │   │   └── TextFolding.cs
│   │   │   ├── Ritma.Core.csproj
│   │   │   └── RitmaTime.cs
│   │   └── Ritma.Infrastructure/
│   │       ├── InMemory/
│   │       │   └── InMemoryStores.cs
│   │       ├── DemoSeeder.cs
│   │       ├── Ritma.Infrastructure.csproj
│   │       └── ServiceCollectionExtensions.cs
│   └── tests/
│       ├── Ritma.Api.Tests/
│       │   ├── AppointmentTests.cs
│       │   ├── AuthTests.cs
│       │   ├── ConfigurationTests.cs                [yeni]
│       │   ├── DemoAndRoutingTests.cs               [değişir]
│       │   ├── ForwardedHeadersTests.cs             [yeni]
│       │   ├── FrontendLinkTests.cs                 [yeni]
│       │   ├── PublicBookingTests.cs
│       │   ├── Ritma.Api.Tests.csproj
│       │   ├── RitmaFactory.cs                      [değişir]
│       │   ├── SettingsAndClientTests.cs
│       │   └── TestClient.cs
│       └── Ritma.Core.Tests/
│           ├── Services/
│           │   ├── AppointmentServiceTests.cs
│           │   ├── BookingServiceTests.cs
│           │   ├── ClientServiceTests.cs
│           │   ├── ProviderServiceTests.cs
│           │   └── ServiceTestBase.cs
│           ├── AppointmentRulesTests.cs
│           ├── FakeTimeProvider.cs
│           ├── InMemoryStoreTests.cs
│           ├── PhoneNumberTests.cs
│           ├── Ritma.Core.Tests.csproj
│           ├── SlotCalculatorTests.cs
│           └── TextTests.cs
├── docs/
│   └── superpowers/
│       ├── plans/
│       │   ├── 2026-11-28-landing-sections.md
│       │   ├── 2026-11-29-backend-and-panel.md
│       │   └── 2026-11-30-frontend-architecture.md      [yeni] uygulama planı
│       └── specs/
│           ├── 2026-11-28-landing-sections-design.md
│           ├── 2026-11-29-backend-and-panel-design.md
│           └── 2026-11-30-frontend-architecture-design.md  [yeni] bu belge
└── frontend/
    ├── .gitignore                                   [yeni] bin/, obj/ vb.
    ├── Ritma.Frontend.sln                                [yeni]
    ├── src/
    │   └── Ritma.Frontend/                               [yeni] sayfaları sunar, /api'yi iletir
    │       ├── Configuration/
    │       │   └── BaseUrl.cs                       [yeni] adres ayarını doğrular
    │       ├── Properties/
    │       │   └── launchSettings.json              [yeni]
    │       ├── Proxy/
    │       │   ├── ApiProxy.cs                      [yeni] istekleri ve yanıtları iletir
    │       │   └── ProxyProblems.cs                 [yeni] 502 ve 504 yanıtları
    │       ├── wwwroot/                             tarayıcıya sunulan dosyalar
    │       │   ├── app/                             giriş, kayıt ve panel
    │       │   │   ├── app.js                       [taşınır]
    │       │   │   ├── appointment-dialog.js        [taşınır]
    │       │   │   ├── auth.js                      [taşınır]
    │       │   │   ├── calendar.js                  [taşınır]
    │       │   │   ├── clients.js                   [taşınır]
    │       │   │   ├── index.html                   [taşınır, değişir]
    │       │   │   ├── login.html                   [taşınır, değişir]
    │       │   │   ├── register.html                [taşınır, değişir]
    │       │   │   ├── session.js                   [taşınır]
    │       │   │   ├── settings.js                  [taşınır]
    │       │   │   └── today.js                     [taşınır]
    │       │   ├── css/                             [yeni] ürün sayfalarının bütün CSS'i
    │       │   │   ├── app.css                      [taşınır] eski app/app.css
    │       │   │   ├── booking.css                  [taşınır] eski r/booking.css
    │       │   │   ├── landing.css                  [taşınır] eski styles.css
    │       │   │   ├── theme.css                    [taşınır] eski shared/theme.css
    │       │   │   └── ui.css                       [taşınır] eski shared/ui.css
    │       │   ├── r/                               rezervasyon ve iptal
    │       │   │   ├── booking.js                   [taşınır]
    │       │   │   ├── cancel.html                  [taşınır, değişir]
    │       │   │   ├── cancel.js                    [taşınır]
    │       │   │   └── index.html                   [taşınır, değişir]
    │       │   ├── shared/                          ortak JS modülleri
    │       │   │   ├── api.js                       [taşınır]
    │       │   │   ├── dates.js                     [taşınır]
    │       │   │   ├── dom.js                       [taşınır]
    │       │   │   └── format.js                    [taşınır]
    │       │   ├── tests/                           tarayıcı testleri, yayınlanmaz
    │       │   │   ├── css/                         [yeni]
    │       │   │   │   ├── e2e.css                  [yeni] panel.e2e.html stilleri
    │       │   │   │   └── unit.css                 [yeni] diğer iki test sayfasının stilleri
    │       │   │   ├── panel.e2e.html               [taşınır, değişir]
    │       │   │   ├── shared.test.html             [taşınır, değişir]
    │       │   │   └── signup-form.test.html        [taşınır, değişir]
    │       │   ├── index.html                       [taşınır, değişir] tanıtım sayfası
    │       │   └── signup-form.js                   [taşınır]
    │       ├── Program.cs                           [yeni] sayfa rotaları ve kurulum
    │       ├── Ritma.Frontend.csproj                     [yeni]
    │       ├── appsettings.Development.json         [yeni]
    │       └── appsettings.json                     [yeni]
    └── tests/
        └── Ritma.Frontend.Tests/                         [yeni] .NET testleri
            ├── ConfigurationTests.cs                [yeni]
            ├── FakeApi.cs                           [yeni] testlerdeki sahte API
            ├── PageTests.cs                         [yeni]
            ├── ProxyErrorTests.cs                   [yeni]
            ├── ProxyTests.cs                        [yeni]
            ├── Ritma.Frontend.Tests.csproj               [yeni]
            └── FrontendFactory.cs                        [yeni]
```

- `backend/tests/Ritma.Api.Tests/` içindeki `StaticFilesTests.cs` silinir; testi `Ritma.Frontend.Tests/PageTests.cs` dosyasına taşınır.
- Eski `web/` klasörü kalmaz. Yeni klasör, proje ve test adlarında `frontend` / `Frontend` kullanılır.
- `mobile/` bu turda oluşturulmaz.
- `wwwroot/` dışındaki dosyalar tarayıcıya sunulmaz. `wwwroot/tests/` geliştirme sırasında `/tests/...` adresinden açılır, `dotnet publish` çıktısına girmez.
- İki `BaseUrl.cs` bilerek ayrıdır. Küçük bir kod tekrarı karşılığında frontend ve API projeleri birbirine bağlanmaz.

### CSS düzeni

- HTML dosyalarında `<style>` etiketi ve `style="..."` özelliği bulunmaz. Stiller `<link rel="stylesheet">` ile bağlanan `.css` dosyalarında tanımlanır.
- Ürün sayfalarının CSS'i HTML ve JS dosyalarından ayrı olarak `wwwroot/css/` içinde durur. Test sayfalarının CSS'i yayınlanmaması için `wwwroot/tests/css/` içindedir.
- Üç test sayfasındaki `<style>` blokları `e2e.css` ve `unit.css` dosyalarına taşınır. Buradaki renkler dosyanın `:root` değişkenleri olur.
- `styles.css`, hangi sayfaya ait olduğu anlaşılsın diye `landing.css` adını alır. Diğer ürün CSS dosyalarının adı değişmez. Ürün CSS kuralları ve dosyaların sayfalara eklenme sırası korunur.
- Tanıtım sayfası ve `signup-form.test.html` göreli CSS yolları kullanır, böylece diskten açıldıklarında da çalışır. Diğer ürün sayfaları `/css/...` yollarını kullanır.
- `calendar.js`, saat çizgilerinin ve randevuların konumunu ve yüksekliğini hesaplayıp satır içi `top` ve `height` değerleri olarak verir. Çalışma sırasında hesaplanan bu değerler bu turda değişmez. Takvimin sabit stilleri `app.css` içinde kalır.

## Ritma.Frontend

### Sayfalar

Bugünkü rota davranışı aynen taşınır:

| Adres | Sunulan dosya |
|---|---|
| `/` | `index.html` |
| `/app/` | `app/index.html` |
| `/app/login.html`, `/app/register.html` | aynı adlı dosyalar |
| `/r/{slug}` | `r/index.html`; kısıt: `^[a-z0-9-]+$` |
| `/r/iptal/{token}` | `r/cancel.html`; kısıt: `^[A-Za-z0-9_-]+$` |

Rota kısıtları `/r/booking.js` gibi dosyaların slug sanılmasını önler. Bilinmeyen sayfalar 404 döner. Oturum yoksa panel bugünkü gibi `shared/api.js` üzerinden giriş sayfasına yönlendirir.

### API proxy'si

Proxy yalnızca `/api` ve altındaki yolları iletir. Hedef adres her zaman `Api:BaseUrl` ayarından gelir. İstekteki `Host`, mutlak URL ya da başka bir değer hedefi değiştiremez. HTTP metodu, yol, sorgu ve gövde korunur. Hedef adres, çözülmüş `Request.Path` yerine isteğin ham yoluyla (`RawTarget`) ve yol yeniden düzenlenmeden kurulur. Aksi hâlde `/api/%252e%252e/x` gibi bir istek `/api` dışına çıkar; bu, geçici bir projede doğrulandı. Ham yolu `/` ile başlamayan istekler 400 alır: "Geçersiz istek adresi."

**İstek başlıkları**
- İstemciden yalnızca `Accept`, `Content-Type` ve `Cookie` aktarılır.
- `Content-Type` olduğu gibi aktarılır, proxy bu başlığı kendisi eklemez. Gövde boş olsa da korunur. Böylece API'nin yalnızca JSON kabul eden CSRF koruması çalışmaya devam eder.
- İstemciden gelen `X-Forwarded-*` ve `Forwarded` başlıkları aktarılmaz. Proxy, bağlantıdan aldığı değerlerle kendi `X-Forwarded-For` ve `X-Forwarded-Proto` başlıklarını yazar.
- Gövde uzunluğunu ve aktarım biçimini `HttpClient` yönetir. Gövde belleğe toplanmadan akış olarak iletilir.

**Yanıt**
- API'nin durum kodu ve gövdesi değişmeden döner. 4xx ve 5xx yanıtları da buna dahildir.
- Yalnızca `Content-Type`, `Set-Cookie`, `Cache-Control`, `Pragma`, `Expires`, `Retry-After` ve `Allow` başlıkları aktarılır.
- Birden fazla `Set-Cookie` başlığı birleştirilmez, her biri ayrı aktarılır.
- Yanıt gövdesi akış olarak iletilir.

**`HttpClient`**
- Ortak çerez deposu, otomatik yönlendirme ve sistem proxy'si kapalıdır. Çerez deposunun kapalı olması, bir kullanıcının çerezinin başka bir kullanıcının isteğine karışmasını önler.
- Bağlantılar yeniden kullanılır, her istek için yeni `HttpClient` bağlantı havuzu açılmaz.
- `IHttpClientFactory` kullanılırsa varsayılan istek logları kapatılır.
- Uygulama kodu başarısız istekleri tekrar göndermez.

**Hatalar**

Proxy hataları API'deki biçimle, `application/problem+json` türünde ve `{ title, status }` olarak döner:

| Durum | Yanıt |
|---|---|
| API'ye bağlanılamıyor ya da yanıt başlamadan bağlantı kesiliyor | 502, "Sunucuya şu an ulaşılamıyor. İşlem tamamlanmış olabilir, tekrar denemeden önce kontrol edin." |
| API 30 saniye içinde yanıt başlıklarını göndermiyor | 504, "Sunucu zamanında yanıt vermedi. İşlem tamamlanmış olabilir, tekrar denemeden önce kontrol edin." |
| Tarayıcı isteği iptal ediyor | API isteği de iptal edilir, hata yanıtı yazılmaz |
| Yanıt gövdesi aktarılırken bağlantı kopuyor | Tarayıcı bağlantısı kesilir, başlamış yanıta JSON hata eklenmez |

Hata loglarına yalnızca HTTP metodu ve hata türü yazılır. Yol, sorgu, gövde, çerez ve hata mesajının kendisi yazılmaz.

## Ritma.Api'deki değişiklikler

### Yalnızca API

- Statik dosya sunumu, `/r/...` sayfa rotaları, `HtmlPage` ve `Web:RootPath` kaldırılır.
- API sözleşmesi ve bilinmeyen `/api` yollarındaki JSON 404 yanıtı değişmez. `/`, `/app/` ve `/r/...` API'de 404 döner.

### Linkler

- `bookingUrl` ve `cancelUrl` artık isteğin `Host` değerinden değil, `Frontend:BaseUrl` ayarından üretilir.
- İki link de aynı yardımcı kodla oluşturulur. `Frontend:BaseUrl` sonunda `/` olsa da linkte çift `/` oluşmaz.
- Linklerin yolu ve iptal anahtarının üretimi değişmez.

### Gerçek IP ve HTTPS bilgisi

- ASP.NET Core'un `ForwardedHeaders` özelliği, istek sınırı ve girişten önce çalışır. Yalnızca `X-Forwarded-For` ve `X-Forwarded-Proto` işlenir; `X-Forwarded-Host` işlenmez. En fazla bir proxy adımı kabul edilir.
- Bu başlıklara yalnızca güvenilen proxy'lerden gelince uyulur. Varsayılan olarak aynı bilgisayar (loopback) güvenilir. Farklı bir sunucudaki `Ritma.Frontend` için IP adresleri `ForwardedHeaders:KnownProxies` ayarına eklenir. Bütün adreslere güvenilmez.
- Güvenilen proxy'den gelen gerçek IP, istek sınırında kullanılır. `X-Forwarded-Proto: https` gelince giriş çerezi `Secure` olur.
- Bu turda `Ritma.Frontend`'in önünde başka bir proxy olmadığı varsayılır. Canlıda HTTPS'i `Ritma.Frontend`'den önce sonlandıran bir proxy olursa `Ritma.Frontend` için de güvenilen proxy ayarı gerekir. Bu, canlıya alma tasarımında ele alınır.

## Ayarlar ve çalıştırma

| Uygulama | Ayar | Development değeri | Kural |
|---|---|---|---|
| Ritma.Frontend | `Api:BaseUrl` | `http://localhost:5028` | Zorunlu |
| Ritma.Api | `Frontend:BaseUrl` | `http://localhost:5030` | Zorunlu |
| Ritma.Api | `ForwardedHeaders:KnownProxies` | boş | İsteğe bağlı IP listesi |

Adresler `http` ya da `https` ile başlayan kök adresler olmalıdır; kullanıcı bilgisi, yol, sorgu ya da parça (`#`) içeremez. Sondaki `/` kabul edilir. Development değerleri `appsettings.Development.json` içindedir. Zorunlu bir adres eksik ya da geçersizse veya `KnownProxies` içinde geçersiz bir IP varsa uygulama, hangi ayarın sorunlu olduğunu belirten bir hatayla başlamaz. Canlı ortam yanlışlıkla localhost'a bağlanmaz.

İki terminalde:

```
dotnet run --project backend/src/Ritma.Api
dotnet run --project frontend/src/Ritma.Frontend
```

Uygulama `http://localhost:5030` adresinden açılır. `Ritma.http`, API'yi doğrudan denemek için 5028'i kullanmaya devam eder.

Ayrı test sunucularında API 5099, frontend 5098 portunu kullanır. API `Frontend__BaseUrl=http://localhost:5098`, frontend `Api__BaseUrl=http://localhost:5099` değişkeniyle başlatılır.

## Testler

Her davranış değişikliğinde önce başarısız olan test yazılır.

**Ritma.Api.Tests**
- Sayfa ve statik dosya testleri `Ritma.Frontend.Tests` projesine taşınır. API'nin eski sayfa yollarında 404 döndüğü doğrulanır. `RitmaFactory`, testler için `Frontend:BaseUrl` değerini verir.
- Rezervasyon ve iptal linkleri, istekteki `Host` farklı olsa da `Frontend:BaseUrl` ile başlar. Sondaki `/` çift `/` oluşturmaz.
- Güvenilen proxy'nin ilettiği farklı IP'ler ayrı istek sınırı kullanır. Güvenilmeyen kaynaktan gelen sahte IP sınırı etkilemez.
- Güvenilen proxy'den gelen HTTPS bilgisiyle çerez `Secure` olur; güvenilmeyen kaynaktan gelen bilgi etkisizdir.
- Güven testlerinde bağlantı IP'si açıkça belirlenir, test sunucusunun boş IP değerine güvenilmez.
- Eksik ya da geçersiz ayarlar uygulamanın başlamasını engeller.

**Ritma.Frontend.Tests** (`WebApplicationFactory.UseKestrel(0)` ve yerel sahte API ile)
- Bütün sayfalar, `/r/booking.js` ve `/css/` altındaki beş dosya doğru içerik türüyle sunulur; bilinmeyen sayfa 404 döner.
- HTML dosyalarında `<style>` etiketi ve `style` özelliği yoktur. Sayfaların bağladığı bütün yerel CSS dosyaları vardır.
- Metot, yol, kodlanmış karakterler, sorgu, gövde, durum kodu ve hata gövdesi korunur.
- `Content-Type`, gövde boş olsa da korunur; istekte yoksa eklenmez.
- `Cookie` ve birden fazla `Set-Cookie` doğru aktarılır. Kullanıcıların çerezleri karışmaz, proxy yönlendirmeleri kendisi izlemez.
- İstemcinin sahte `X-Forwarded-*` başlıkları yerine bağlantının gerçek değerleri gönderilir. İzin listesinde olmayan başlıklar iki yönde de aktarılmaz.
- 502, 504, istemcinin iptali ve yarıda kesilen yanıt yukarıdaki gibi ele alınır. Başarısız bir POST bir kez gönderilir.
- Loglara yol, sorgu ya da iptal anahtarı yazılmaz.
- Eksik ya da geçersiz `Api:BaseUrl` uygulamanın başlamasını engeller.

**Uçtan uca**
- API ve frontend test sunucuları birlikte çalışırken `signup-form`, `shared` ve dört panel E2E grubu 5098 üzerinden geçer. `signup-form` ayrıca diskten açılarak çalıştırılır.
- E2E, 1280 ve 360 piksel genişlikte çalıştırılır. Bilinen "Failed to fetch" sorunu görülürse hata kodu alınır ve sonuç açıkça bildirilir; bu değişiklikle çözülmüş sayılmaz.
- Tarayıcıdan alınan rezervasyon ve iptal linklerinin 5098'i gösterdiği ve açıldığı kontrol edilir.
- Yayın çıktısında sayfaların bulunduğu, `wwwroot/tests/` klasörünün bulunmadığı kontrol edilir.

## Uygulama sırası

1. `Ritma.Frontend` ve test projesi oluşturulur, sayfalar taşınır. CSS yeni klasörlere ayrılır.
2. Proxy ve hata durumları eklenir.
3. API'nin link, IP ve HTTPS davranışı güncellenir. API'den sayfa sunumu kaldırılır.
4. İki uygulama birlikte test edilir, yayın çıktısı kontrol edilir.
5. `CLAUDE.md` yeni klasörlere, portlara, iki sunuculu çalıştırma ve test komutlarına göre güncellenir. Framework, npm ve NuGet yasakları değişmez.

Ara adımlarda çalışan bir uygulama kalması için API'deki sayfa sunumu, `Ritma.Frontend` hazır olduktan sonra kaldırılır. O zamana kadar API'nin `Web:RootPath` ayarı taşınan klasörü gösterir.

## Benim kararlarım (düzeltebilirsin)

- Frontend için 5030, API için mevcut 5028 portu kullanılır.
- Frontend'in kendi çözüm dosyası (`frontend/Ritma.Frontend.sln`) olur. Testler iki ayrı komutla çalışır.
- Proxy bütün başlıkları değil, yalnızca bugün gereken başlıkları aktarır. API yeni bir başlığa ihtiyaç duyarsa listeye ve testlere eklenir.
- API'nin yanıt vermeye başlaması için 30 saniye beklenir. Otomatik tekrar yapılmaz.
- Tarayıcı testleri `wwwroot/tests/` altında kalır ama yayınlanmaz.
- Ürün CSS dosyaları `wwwroot/css/` altında toplanır. JS dosyaları kullanıldıkları sayfaların yanında ya da `shared/` içinde kalır.

## Uygulayana kalanlar

- Depo yapısında gösterilen dosyaların iç düzeni.
- Testlerdeki yardımcı sınıfların iç düzeni. Uçtan uca proxy testlerinde gerçek yerel bağlantı kullanılır; HTTPS ve IPv6 gibi bağlantı değerleri `ApiProxy` doğrudan çağrılarak test edilebilir.
