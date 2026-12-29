# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Proje Özeti

Ritma; danışman, koç, eğitmen, diyetisyen gibi serbest çalışan hizmet sağlayıcılar için bir randevu ve müşteri takip sistemi. Projede üç parça var:

- **Backend API** (`backend/`): sağlayıcı kaydı ve girişi, müşteriler, randevular, çalışma saatleri ve danışanın linkten randevu alıp iptal etmesi. Yalnızca `/api/...` yollarına cevap verir, sayfa sunmaz. Bağlantı değeri (`ConnectionStrings:Ritma`) verilmişse veriler PostgreSQL'de (Neon) kalıcı olarak durur; değer verilmemişse bellekte durur ve sunucu yeniden başlayınca silinir. Değer verilmiş ama veritabanına ulaşılamıyorsa API, nedeni `Ritma.Database` loguna yazıp başlamaz (sessizce belleğe düşmez).
- **Frontend** (`frontend/`): bütün sayfaları sunan ayrı bir .NET uygulaması (`Ritma.Frontend`). `/api` isteklerini kendi proxy'siyle API'ye iletir.
  - Tanıtım sayfası (`/`).
  - Sağlayıcı paneli (`/app/`): **Bugün**, **Müşteriler**, **Takvim** (haftalık ve aylık), **Ayarlar** sekmeleri. Giriş `/app/login.html`, kayıt `/app/register.html`; giriş yapılmadan `/app/` açılırsa giriş sayfasına yönlendirir.
  - Danışan sayfaları: rezervasyon (`/r/{slug}`) ve iptal (`/r/iptal/{token}`).
- **Mobil** (`mobile/`): ileride yapılacak, henüz yok. API bu yüzden istemciden bağımsız tasarlanır.

Kullanıcıyla Türkçe konuşulur. Kullanıcının gördüğü bütün metinler (API ve proxy hata mesajları dahil) Türkçedir. Tanıtım sayfasına henüz verilemeyecek sözler (ücretsiz kullanım, tarih vb.) yazılmaz.

Tasarım belgeleri ve uygulama planları `docs/superpowers/` altındadır.

## Depo yapısı

```
backend/
  Ritma.sln
  Ritma.http                  API'yi elle denemek için örnek istekler (doğrudan API'ye, 5028)
  src/Ritma.Core/             modeller ve iş kuralları; ASP.NET Core türü kullanmaz
  src/Ritma.Infrastructure/   bellek içi ve PostgreSQL depoları (Postgres/), demo verisi, açılış kontrolü
  src/db/migrations/          veritabanı şeması: numaralı SQL betikleri (Infrastructure'a gömülür)
  src/Ritma.Api/              Minimal API uç noktaları, giriş (sayfa sunmaz)
  tests/Ritma.Core.Tests/
  tests/Ritma.Api.Tests/
frontend/
  Ritma.Frontend.sln
  src/Ritma.Frontend/         sayfa rotaları, API proxy'si (Proxy/), adres ayarı (Configuration/), güvenlik başlıkları (Security/)
    wwwroot/
      index.html              tanıtım sayfası
      css/                    ürün CSS'i: theme.css (:root renkleri), ui.css, landing.css, app.css, booking.css
      shared/                 JS yardımcıları (api, dates, dom, format)
      app/                    sağlayıcı paneli (ES modülleri)
      r/                      danışanın rezervasyon ve iptal sayfaları (ES modülleri)
      tests/                  tarayıcıda açılan test sayfaları; CSS'i tests/css/ içinde; yayına girmez
  tests/Ritma.Frontend.Tests/ sayfa, proxy ve ayar testleri (yerel sahte API ile)
docs/superpowers/             tasarım belgeleri ve planlar
.github/workflows/            deploy-api.yml, deploy-frontend.yml: main'e girince test + Azure'a yayın
docs/deployment/              Azure F1 test yayını rehberi, oturum devir notu, Google ile giriş ve yazarak randevu (Gemini) kurulumu
docs/testing/                 canlı test bulguları, migration kontrolleri, son test planı ve yazarak randevu cümleleri
```

### Tanıtım sayfası (`frontend/src/Ritma.Frontend/wwwroot/index.html`)

Yukarıdan aşağıya: **Hero** (`.hero`; `.hero__actions` içinde `/app/register.html`'e giden "Hesap oluştur" butonu ve `/app/login.html`'e giden ikincil "Giriş yap" butonu), **Tanıdık geldi mi?** (`.problem`, mesajlaşma baloncukları; gerçek bir uygulamayı taklit etmez, logo veya marka kullanılmaz), **Nasıl çalışır?** (`.steps`), **Kimler için?** (`.audience`), **Hesabını oluştur** (`.start`, `id="start"`; aynı iki bağlantı), **Alt bilgi** (`.footer`).

- Sayfada form ve JavaScript yoktur. Eski erken erişim formu (`signup-form.js`) hiçbir servise bağlı olmadığı ve gerçek kayıtla çeliştiği için 2026-12-18'de kaldırıldı; frontend testleri formun geri gelmediğini kontrol eder.
- Sayfa yalnızca `theme.css` ve `landing.css` yükler; `ui.css`'teki `.button--ghost` gibi sınıflar burada yoktur, gereken stil `landing.css`'e eklenir.
- "Hesap oluştur" ve "Giriş yap" bağlantıları mutlak yoldur, sayfa diskten açılınca çalışmaz (bilerek kabul edildi).

## Teknoloji

- **Backend:** C# / .NET 10, ASP.NET Core Minimal API. NuGet'ten yalnızca şu test paketleri alınır: `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `Microsoft.AspNetCore.Mvc.Testing`. Uygulama kodunda tek dış paket `Npgsql`'dir (PostgreSQL sürücüsü, yalnızca `Ritma.Infrastructure`'da); EF Core, Dapper vb. kullanılmaz. Parola karması, çerezle giriş ve istek sınırlama ASP.NET Core'un kendi parçalarından gelir.
- **Frontend sunucusu:** C# / .NET 10, ASP.NET Core. Proxy `HttpClient` ile yazılmıştır (YARP vb. yok). Hiçbir backend projesine referans vermez. Test projesi backend'dekiyle aynı dört paketi aynı sürümlerle kullanır.
- **Frontend sayfaları:** yalnızca HTML, CSS ve JavaScript. Panel ve danışan sayfalarında ES modülleri (`<script type="module">`) kullanılır, çünkü bu sayfalar sunucu üzerinden açılır.
- Yazı tipleri Google Fonts'tan gelir: başlıklarda Fraunces, metinlerde Inter.

## Komutlar

- **Sunucular (iki terminal):** `dotnet run --project backend/src/Ritma.Api` (API, 5028) ve `dotnet run --project frontend/src/Ritma.Frontend` (sayfalar, 5030). Uygulama `http://localhost:5030` adresinden açılır, frontend `/api` isteklerini API'ye iletir. API'nin kendi adresinde sayfalar 404 döner.
- **Zorunlu adres ayarları:** API'de `Frontend:BaseUrl`, frontend'de `Api:BaseUrl`. Development değerleri `appsettings.Development.json` içindedir. Değer `http`/`https` ile başlayan bir kök adres olmalıdır (yol, sorgu, `#` ya da kullanıcı bilgisi olmaz; sondaki `/` kabul edilir). Eksik ya da geçersizse uygulama, hangi ayarın sorunlu olduğunu söyleyen bir hatayla başlamaz.
- **Gizli değerler (`.env`):** Development'ta API, `ConnectionStrings__Ritma` gibi gizli değerleri `.env` dosyasından okur (`Configuration/DotEnvFile.cs`). Dosya API klasöründen üst klasörlere doğru aranır, ilk bulunan kullanılır. Aynı ad ortam değişkeni olarak verilmişse ortam değişkeni geçerlidir. Testing ve Production'da okunmaz. Şablon: `backend/.env.example`.
- **Google ile giriş ayarları (isteğe bağlı):** API'de `Google:ClientId` ve `Google:ClientSecret`. İkisi de yoksa özellik kapalıdır (`GET /api/auth/google` → `enabled: false`, buton görünmez, öteki uçlar 404); yalnızca biri verilirse API başlamaz. Kurulum: `docs/deployment/google-sign-in.md`.
- **Yazarak randevu ayarları (isteğe bağlı):** API'de `Gemini:ApiKey`, `Gemini:AllowedEmails` (virgülle, özelliği görecek hesaplar) ve `Gemini:Model` (varsayılan `gemini-3.5-flash-lite`). Anahtar yoksa özellik kapalıdır; anahtar varken izin listesi boşsa API başlamaz. Kurulum: `docs/deployment/gemini-setup.md`.
- **Demo hesabı** (yalnızca Development ortamında yüklenir): `demo@ritma.local` / `demo1234`. Rezervasyon linki: `/r/demo-danisman`. Hesap yoksa kurulur; varsa müşterileri, randevuları ve oturumları korunur (veritabanı modunda zamanla randevular geçmişte kalır, E2E'nin eklediği müşteriler birikir).
  - **Demo verisini sıfırlama:** `dotnet run --project backend/src/Ritma.Api -- --reset-demo-data`. Yalnızca Development + veritabanı modunda çalışır; demo hesabının müşteri ve randevularını tek işlemde siler, ardından ayrı bir adımda bugüne göre yeniden kurar; yeniden kurma yarıda kalırsa demo boş ya da eksik kalır ve komut tekrar çalıştırılır. Hesap kaydına, oturumlara ve diğer hesaplara dokunmaz. Yalnızca komut satırından tetiklenir (ortam değişkeni ya da gizli değer dosyası tetikleyemez); `--Demo:ResetData=true` aynı işi yapar ve yalnızca testler için vardır. **Claude bu bayrağı yalnızca kullanıcının o seferlik açık onayıyla kullanır.**
- **Backend testleri:** `dotnet test backend/Ritma.sln`. PostgreSQL testleri **ayrı** bir test veritabanında çalışır: `ConnectionStrings__RitmaTest` (ortam değişkeni ya da gizli değer dosyası; şablon `.env.example`). Testler oradaki tabloları siler ve yeniden kurar.
  - Değer yoksa (ya da ortam değişkeni `-` ise) PostgreSQL testleri atlanır; değer geliştirme veritabanını gösteriyorsa bu testler bağlanmadan başarısız olur. Karşılaştırma sunucu, port ve veritabanı adına bakar; kullanıcı adı karşılaştırmaya girmez, `Database` yazılmamışsa kullanıcı adı veritabanı adı sayılır, `-pooler` eki ve `localhost`/`127.0.0.1`/`::1` yazımları aynı sayılır. Geliştirme değeri ortam değişkeninden ve gizli değer dosyasının test ve API klasörlerinden bulunan kopyalarından okunur.
  - **İşaret tablosu:** testler tabloları yalnızca `public.ritma_test_database_marker` tablosu olan veritabanında siler; tablo yoksa hiçbir şey silmeden durur. Bu tabloyu kullanıcı test veritabanına bir kez elle ekler (`CREATE TABLE ritma_test_database_marker ();`). Testler onu hiçbir zaman oluşturmaz ya da silmez; Claude da eklemez.
  - Test sunucuları `RitmaFactory`'den türer; bağlantıyı her zaman kendisi verir (boş = bellek) ve uygulama onaylı test veritabanı dışında bir veritabanı kaydederse test bağlantı açılmadan durur (`DatabaseIsolationTests`). Testler geliştirme veritabanına asla bağlanmamalıdır.
  - Çalışan geliştirme API'si `bin` klasörünü kilitlerse testler `--artifacts-path <geçici-klasör>` ile ayrı klasöre derlenir.
  - Yeni bir migration, `TestDatabase.ResetAsync(bağlantı, "00N_…")` ile o betikten önceki şemaya kurulup eski veriyle denenir (örnek: `Migration004Tests`). Önceki migration testlerinin beklediği betik sayısı (`applied`) da bir artırılır.
  - Hızlı çalıştırma: önce `dotnet build backend/Ritma.sln`, sonra ayrı süreçlerde aynı anda `dotnet test … --no-build`: Core (1 sn), API `--filter "FullyQualifiedName!~.Postgres."` (10 sn) ve `--filter "FullyQualifiedName~.Postgres."` (2 dk). PostgreSQL testleri tek veritabanını paylaşır, kendi içinde bölünmez.
- **Frontend testleri:** `dotnet test frontend/Ritma.Frontend.sln`.
- **Tarayıcı testleri:** test sayfaları tarayıcıda açılır, en altta "N/N geçti" yazar. Başsız çalıştırmak için (Git Bash; `msedge` PATH'te değildir): `"/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe" --headless=new --disable-gpu --user-data-dir="$(cygpath -m "$(mktemp -d)")" --virtual-time-budget=5000 --dump-dom "<adres>"` ve çıktıda `id="summary"` aranır. `--dump-dom` iframe içeriğini göstermez; başarısız testler `li.fail` satırlarında okunur. Dosyalar `frontend/src/Ritma.Frontend/wwwroot/tests/` altındadır, sunucu üzerinden `/tests/...` adresiyle açılır.
  - `shared.test.html` ve `google.test.html` (Google butonu ve dönüş sayfası; API taklit edilir): sunucu üzerinden açılır.
  - `text-appointment.test.html` (yazarak randevu kutusu ve dolu açılan form; API taklit edilir): sunucu üzerinden açılır.
  - `panel.e2e.html`: iki sunucu açıkken uçtan uca testler. Parametreler: `suite=today,clients,calendar,booking` ve `w=` (iframe genişliği, varsayılan 1280; mobil için `w=360`). Daha uzun bir `--virtual-time-budget` (ör. 60000) gerekir. `suite` verilmezse yalnızca `today` çalışır. Temizlik randevuları silmez, iptal eder; eklenen müşteriler sunucu kapanana kadar kalır. `today` testleri için bugün 17:00–23:30 arasında 60 dakikalık boş bir aralık gerekir. İstek sınırına takılmamak için iki E2E çalıştırması arasında bir dakika beklenir. Gruplar tek tek, aralarında 60 saniye beklenerek arka planda çalıştırılır.
  - Ekran görüntüsü: başsız Edge `--window-size=360,…` ile sayfayı daha geniş çizip 360'ta kırpar, sayfa sağdan kesik görünür. Dar ekran görüntüsü için sayfa 360 piksel genişliğinde bir iframe içinde açılır.
- **Test için ayrı sunucular (ayrı arka plan görevlerinde):** 5028/5030'daki geliştirme sunucularıyla çakışmaz; demo hesabı yalnızca Development'ta yüklenir. Testler frontend adresinden (5098) yapılır. Development'taki API gizli değer dosyasını okuduğu için bu sunucular **geliştirme veritabanını** kullanır: E2E'nin eklediği müşteriler ve iptal ettiği randevular kalıcıdır. Geliştirme veritabanına dokunmadan denemek için API komutunun sonuna `"--ConnectionStrings:Ritma="` eklenir (boş değer = bellek; Windows'ta ortam değişkeni boş verilemez). API logunda "veriler yalnızca bellekte" satırı görülmeden E2E başlatılmaz.
  - API: `ASPNETCORE_ENVIRONMENT=Development Frontend__BaseUrl=http://localhost:5098 dotnet run --project backend/src/Ritma.Api --no-launch-profile --urls http://localhost:5099`
  - Frontend: `ASPNETCORE_ENVIRONMENT=Development Api__BaseUrl=http://localhost:5099 dotnet run --project frontend/src/Ritma.Frontend --no-launch-profile --urls http://localhost:5098`
  - Google butonunu gerçek anahtar olmadan görmek için API komutuna `--Google:ClientId=deneme --Google:ClientSecret=deneme` eklenir; Google'a gidiş çalışmaz.
  - Yazarak randevu kutusunu gerçek anahtar olmadan görmek için API komutuna `--Gemini:ApiKey=deneme --Gemini:AllowedEmails=demo@ritma.local` eklenir. **Hazırla**'ya basılırsa gerçek Google'a istek gider; Claude gerçek denemeyi yalnızca kullanıcının onayıyla yapar.
  - Geliştirme API'si `bin`'i kilitliyse test sunucusu `--artifacts-path` çıktısındaki DLL'den açılır: `dotnet <geçici-klasör>/bin/Ritma.Api/debug/Ritma.Api.dll --urls …` (ayarların okunması için komut `backend/src/Ritma.Api` klasöründen çalıştırılır; frontend için de aynısı).
- **Linkten randevu uç noktaları (elle deneme):** `GET /api/public/providers/{slug}` ve `/slots`, `POST /api/public/providers/{slug}/bookings` (`start`, `fullName`, `phone`, `email`), `GET /api/public/bookings/{token}`, `POST /api/public/bookings/{token}/cancel` (gövde `{}`).
- **Sunucunun hazır olmasını beklemek (Git Bash):** `curl -s --retry 30 --retry-delay 1 --retry-connrefused -o /dev/null -w "%{http_code}\n" <adres>`. Frontend için `http://localhost:5098/`, API için `http://localhost:5099/api/public/providers/demo-danisman`; ikisi de `200` dönünce testler başlatılır. API'nin kök adresi (`/`) 404 döner.
- **Canlı (Azure F1) adresleri denemek:** `curl -s -m 120 -o /dev/null -w "%{http_code}\n" <adres>`; her adres bir kez denenir. Uyuyan uygulamanın ilk yanıtı bizim gözlemimizde 40–70 saniye sürdü (platform garantisi değil), sonraki istekler 1–2 saniye.
- **Sunucuyu durdurmak:** Önce sürecin gerçekten Ritma sunucusu olduğu doğrulanır (PID, komut satırında `Ritma.Api` ya da `Ritma.Frontend`, dinlediği port). Önce normal kapatma denenir (`taskkill /PID <pid>`, `/F` olmadan). Sunucu konsol uygulaması olduğu için bu reddedilirse ve kapatmak gerçekten gerekiyorsa yalnızca o PID `/F` ile kapatılır; `/T` kullanılmaz. Başka uygulamaların süreçlerine (diğer .NET, MSBuild, Visual Studio, Windows) dokunulmaz.
  - PID, Git Bash'te `netstat -ano | grep ":5099" | grep LISTEN` ile bulunur; PowerShell'de `Get-CimInstance Win32_Process -Filter "ProcessId=<pid>" | Format-List Name,CommandLine` ile doğrulanır. Süreç adları `Ritma.Api.exe` (test portu 5099) ve `Ritma.Frontend.exe` (test portu 5098). `/F` ile kapatılan sunucunun arka plan görevi "failed" (çıkış kodu 1) görünebilir; kapatma bilerek yapıldıysa bu tek başına hata sayılmaz.
- **İstek logu:** `env "Logging__LogLevel__Microsoft.AspNetCore.Hosting.Diagnostics=Information" dotnet run …`. Adında nokta olan değişken Bash'te `VAR=x` biçimiyle verilemez. Bu log istek yolunu ve sorgusunu yazar, yani iptal anahtarı ya da müşteri arama metni içerebilir; paylaşılmadan önce bunlar temizlenir.
- **Python yok:** `python` çalışmaz (Microsoft Store kısayoluna düşer). Metin düzenlemek için Edit/Write ya da `sed` kullanılır.
- **Git Bash'te Türkçe:** uygulama loglarındaki Türkçe harfler bozuk görünür (`yaln�zca`); logda Türkçe harf içermeyen bir parça aranır (ör. `grep "Ritma.Database"`). Türkçe metindeki `'` (ör. `API'nin`) `sed`'in tek tırnağını bozar; böyle düzenlemeler Edit ile yapılır.
- **Yayın çıktısı:** `dotnet publish frontend/src/Ritma.Frontend -c Release -o <geçici-klasör>`. Çıktıda `wwwroot/index.html` ve `wwwroot/css/` bulunur, `wwwroot/tests/` bulunmaz.
- **CI (GitHub Actions):** `main`'e `backend/**` girince API'yi, `frontend/**` girince frontend'i test eder ve Azure'a (`ritma-api`, `ritma-frontend`) OIDC ile yükler. CI'da `ConnectionStrings__RitmaTest=-` verilir, PostgreSQL testleri atlanır. PR açılınca test çalışmaz, testler ilk kez merge'ten sonra çalışır. Frontend yüklemesi `clean: true` ile yapılır (pakette olmayan eski dosyalar silinir). Actions'ın yeşil olması uygulamanın açıldığını göstermez; adres ayrıca denenir.

## Kurallar

- **Dosya, klasör, sınıf ve uç nokta adları İngilizce olur** (ör. `page-error.js`, `images/`). Yeni proje ve klasör adlarında `frontend`/`Frontend` kullanılır, `web`/`Web` kullanılmaz. Kullanıcının gördüğü yazılar Türkçe kalır.
- CSS sınıf adları mevcut düzene uyar: `bolum__parca` biçiminde, İngilizce (ör. `hero__title`, `booking__day`).
- **CSS HTML'den ayrıdır:** HTML dosyalarında `<style>` etiketi ve `style="..."` özelliği bulunmaz (frontend testleri bunu kontrol eder). Ürün CSS'i `wwwroot/css/` içindedir; test sayfalarının CSS'i `wwwroot/tests/css/` içindedir ve yayınlanmaz. Tanıtım sayfası diskten açılabilsin diye göreli CSS yolu, diğer sayfalar `/css/...` kullanır. Tek istisna: `calendar.js` saat çizgilerinin ve randevuların hesaplanan `top` ve `height` değerlerini satır içi verir; takvimin sabit stilleri `app.css` içindedir.
- Yeni renkler doğrudan yazılmaz; `:root` değişkeni olarak eklenir. Genel renkler `wwwroot/css/theme.css`, panel ve rezervasyona özgü olanlar (randevu durumları vb.) `wwwroot/css/ui.css` içindedir. Butonlar ortak `.button` sınıfını kullanır.
- Sayfalar mobilde de düzgün görünmeli ve klavyeyle kullanılabilmeli.
- `Ritma.Core` ASP.NET Core türü kullanmaz. Depo arayüzleri Core'da, uygulamaları Infrastructure'dadır.
- Bir sağlayıcı yalnızca kendi verisini görebilir. Aynı saate iki randevu yazılamaz. İptal linkleri tahmin edilemez olmalıdır.
- **Müşteri alanları ve eşleştirme:** yalnızca ad soyad ve telefon zorunludur; e-posta, doğum tarihi ve cinsiyet isteğe bağlıdır, doldurulursa kontrol edilir (boş e-posta `null` saklanır). Müşteri **sağlayıcı + normalize telefon + `TextFolding.Fold` ile sadeleştirilmiş tam ad** ile tekildir (veritabanında `clients_provider_phone_name_key`). Aynı telefonla farklı adlı kişiler ayrı müşteridir; panel bunu `sharesPhone` ile yalnızca bilgi olarak gösterir. Linkten randevu var olan müşterinin kaydını **değiştirmez**; formda yazılan ad ve e-posta randevuda (`BookedName`, `BookedEmail`) saklanır.
- Tarih ve saatler İstanbul'a göre yorumlanır: backend'de `RitmaTime` ve `TimeProvider` (`DateTime.Now` değil), sayfalarda `shared/dates.js` kullanılır. API'ye gönderilen tarih-saatte ofset zorunludur (ör. `+03:00`).
- Randevu çakışma kontrolü ve kayıt aynı `IProviderLock` kilidi içinde yapılır.
- **Veritabanı şeması:** tablolar `backend/src/db/migrations/NNN_aciklama.sql` betikleriyle kurulur (`Ritma.Infrastructure`'a gömülü kaynak). API açılışta bağlantı varsa `SELECT 1` çalıştırır, sonra `schema_migrations`'ta kaydı olmayan betikleri tek işlemde sırayla çalıştırır; sonuç `Ritma.Database` loguna yazılır. **Çalışmış bir betik değiştirilmez**, değişiklik yeni numaralı betikle yapılır. Bağlantı hatası loglarında yalnızca `DatabaseErrors`'ın sabit nedenleri yazılır; istisna nesnesi ve mesajı loga verilmez (Npgsql mesajları sunucu adı ve parola içerebilir). Açılışta betiklerden sonra `ClientNameRepair`, `full_name_folded` değeri boş kalmış eski müşterileri doldurur.
- **Çalışma sırasındaki veritabanı hataları:** `DatabaseErrorMiddleware` her `DbException`'ı 503 ve sabit Türkçe mesaja çevirir; `Ritma.Database` loguna yalnızca HTTP metodu ve sabit neden yazılır (yol, sorgu, istisna yazılmaz). Kimlik doğrulamadan önce çalışır, Development'taki hata sayfasına da düşmez.
- Servisler `Result<T>` döner; API hataları `Problems` ile `{ title, status, errors?, detail? }` biçiminde verilir. İstekteki tarih ve saatler metin olarak alınıp `InputParsing` ile ayrıştırılır.
- `/api` altındaki POST/PUT istekleri gövde boş olsa da JSON olmalıdır, yoksa 415 döner (CSRF koruması). Sayfalarda istekler `shared/api.js` ile yapılır.
- Kayıt, giriş (Google'ın `start`, `callback` ve `link` adımları dahil) ve linkten randevu alma IP başına ortak bir istek sınırına tabidir (`RateLimiting:PermitPerMinute`: varsayılan 10, Development'ta 120); aşılırsa 429 döner.
- API testleri `RitmaFactory` ile "Testing" ortamında ve bellek modunda çalışır: saat 2026-12-01 09:00'a (+03:00) sabittir, demo verisi yüklenmez. PostgreSQL testleri `PostgresFactory` ve `[PostgresFact]` kullanır, `Postgres` koleksiyonunda sırayla çalışır. Bunun dışında bir ortam ya da istek sınırı gerekiyorsa factory'den türetilir. Frontend testleri `FrontendFactory` ile gerçek bir port açar ve yerel sahte API (`FakeApi`) kullanır.
- Bellek içi depolar kayıtlı nesnenin kendisini döndürür: bir testte sonraki güncelleme önceki sonucun (`ok.Value`) alanlarını da değiştirir; her kontrol bir sonraki güncellemeden önce yapılır.
- API testlerinde çerezli istemci `TestClient.NewClient` ile kurulur. Çerez süresini sahte saate göre değerlendiren `FakeClockCookieHandler` kullanılır; yerleşik `HandleCookies` gerçek saate baktığı için sabit test tarihinden 7 gün sonra oturum düşer.
- Yayın Linux'ta çalışır: dosya ve yol adlarında büyük-küçük harf birebir tutmalıdır.
- E2E testleri oluşturdukları veriyi `trackAppointment()` ya da `onCleanup()` ile kaydeder; her grubun sonunda geri alınır. Önceki testin ürettiği değere `needs()` ile bağlanılır.
- DOM'da içerik değiştirmek için `shared/dom.js` içindeki `fill()` kullanılır; yerleşik `append()` `null` değerini "null" metni olarak yazar.
- `wwwroot/r/` altındaki dosyalar uzantılı olur; uzantısız adlar `/r/{slug}` rotasına düşer. Rota kısıtları: slug `^[a-z0-9-]+$`, iptal anahtarı `^[A-Za-z0-9_-]+$`.
- Belirsiz yeni isteklerde `brainstorming` dahil diğer becerilerden önce `refine-prompt` kullanılır.
- Superpowers planlarında görev başlıkları `### Task N: …` biçiminde yazılır; plan betikleri (`task-start`) "Görev N" başlığını tanımaz.
- `bookingUrl` ve `cancelUrl`, isteğin `Host` değerinden değil, API'nin `Frontend:BaseUrl` ayarından üretilir.
- **Frontend proxy'si** (`Proxy/ApiProxy.cs`):
  - Yalnızca `/api` ve altını iletir (`/apix` iletilmez). Hedef her zaman `Api:BaseUrl` ayarıdır; istekteki `Host` ya da mutlak adres hedefi değiştiremez.
  - Hedef yol, çözülmüş `Request.Path` yerine ham yoldan (`RawTarget`) yeniden düzenlenmeden kurulur; yoksa `/api/%252e%252e/x` gibi bir istek `/api` dışına çıkar. Ham yolu `/` ile başlamayan istek 400 alır.
  - İstekte yalnızca `Accept`, `Content-Type` ve `Cookie` aktarılır; `Content-Type` proxy tarafından eklenmez. İstemcinin `X-Forwarded-*` ve `Forwarded` başlıkları atılır, proxy bağlantıdan aldığı değerlerle kendi `X-Forwarded-For` ve `X-Forwarded-Proto` başlıklarını yazar.
  - Yanıtta yalnızca `Content-Type`, `Set-Cookie` (her biri ayrı), `Cache-Control`, `Pragma`, `Expires`, `Retry-After` ve `Allow` aktarılır. Durum kodu ve gövde değişmez; gövdeler iki yönde de akış olarak iletilir.
  - `HttpClient`'ta ortak çerez deposu, otomatik yönlendirme ve sistem proxy'si kapalıdır. Uygulama kodu başarısız istekleri tekrar göndermez. GET/HEAD dışındaki her istekte gövde boş olsa da boş içerik verilir: `SocketsHttpHandler`, API bağlantıyı yanıtsız kapatınca gövdesiz isteği kendisi tekrar gönderebiliyor, bu ayar yazma isteklerinin (POST/PUT/DELETE) tekrarlanmasını önler. GET/HEAD istekleri handler tarafından yine tekrarlanabilir.
  - Hatalar `application/problem+json` olarak döner: API'ye ulaşılamazsa 502, 30 saniyede yanıt başlıkları gelmezse 504. Tarayıcı isteği iptal ederse API isteği de iptal edilir; yanıt başladıktan sonra kopan bağlantıya JSON hata eklenmez.
  - Proxy loglarına yalnızca HTTP metodu ve hata türü yazılır; yol, sorgu, gövde, çerez, iptal anahtarı ve hata mesajının kendisi yazılmaz.
- API, kullanıcının IP ve HTTPS bilgisini yalnızca güvenilen proxy'den alır (yalnızca `X-Forwarded-For` ve `X-Forwarded-Proto`, en fazla bir adım). Varsayılan olarak yalnızca aynı bilgisayara güvenilir. Frontend başka bir sunucudaysa IP'si `ForwardedHeaders:KnownProxies` **listesine** eklenir (ör. `ForwardedHeaders__KnownProxies__0=10.0.0.5`). `IPAddress.TryParse`, `010.0.0.5` değerini `8.0.0.5` olarak okur; bu yüzden geçersiz ya da eksik IP'lerde API başlamaz, bu kontrol gevşetilmez. Frontend'in önüne başka bir proxy konursa ek ayar gerekir. Azure'da bu yüzden istek sınırı bütün kullanıcılar için ortaktır; MVP v1.0'da bilerek kabul edildi (`docs/deployment/azure-free-test.md` bölüm 10).
- **Giriş çerezi:** `HttpOnly`, `SameSite=Lax`; Production'da her zaman `Secure` (`CookieSecurePolicy.Always`), diğer ortamlarda isteğin şemasına göre (Development ve testler HTTP kullanır).
- **Google ile giriş** (`Auth/Google*.cs`, `Features/GoogleAuthEndpoints.cs`, `app/google*.js`):
  - Google tarayıcıyı `/app/google.html` sayfasına döndürür; sayfa kodu API'ye JSON olarak gönderir. API yönlendirme yapmaz, proxy'nin başlık listesi bu yüzden değişmez.
  - Bağlı hesap yalnızca Google numarasıyla (`google_subject`) bulunur, e-postayla değil. E-posta parolalı bir hesapta kayıtlıysa otomatik bağlanmaz, parola bir kez sorulur: kayıtta e-posta doğrulanmadığı için hesabı başkası açmış olabilir. Bu kural gevşetilmez.
  - Kimlik belgesinin imzası doğrulanmaz, çünkü belge doğrudan Google'dan TLS ile alınır; tarayıcıdan gelen bir belge asla kabul edilmez.
  - `Provider.PasswordHash` null olabilir (Google ile açılan hesap); o hesaba parolayla girilemez.
  - `Ritma.Google` loguna yalnızca sabit nedenler yazılır; kod, belge, e-posta, gizli anahtar ve Google'ın yanıtı yazılmaz.
- **Yazarak randevu** (`Assistant/`, `Features/AppointmentDraftEndpoints.cs`, Core'da `AppointmentDraftService`, `app/text-appointment.js`):
  - `POST /api/appointments/draft` yalnızca taslak döner, kayıt yapmaz; kayıt `POST /api/appointments` ile ve kullanıcının onayıyla olur.
  - Gemini'ye yalnızca cümle, bugünün tarihi ve 14 günlük gün listesi gider; müşteri listesi, telefon, e-posta ve takvim gitmez. Gövdede `"store": false` zorunludur (varsayılan, Google'da saklamaktır). Eşleştirme ve çakışma kontrolü Ritma'dadır. Yalnızca tam kelime eşleşen tek müşteri seçili gelir (`clientIsExact`); benzer adlar listelenir, seçimi danışman yapar.
  - Ücretsiz katmanda yazılanlar Google ürünlerini geliştirmekte kullanılabilir: denemelerde uydurma isim kullanılır, izin listesi gerçek danışmanlara açılmaz.
  - Model gün yazılmamış cümlede bugünü varsayabiliyor; `AppointmentDraftService` bugünü yalnızca cümlede bugünü anlatan bir söz varsa kabul eder, yoksa tarihi boş bırakır.
  - Yalnızca Google'ın geçici sunucu hataları (5xx) yeniden denenir: en fazla iki kez, toplam 15 saniye. 429 ve diğer hatalar tekrarlanmaz.
  - İzin listesinde olmayan hesap 404 alır, `GET /api/auth/me` ona `textAppointments: false` döner. Danışman başına günde 50 istek sınırı vardır (bellekte).
  - Gemini'nin yanıtı güvenilmeyen veridir. `Ritma.Assistant` loguna yalnızca sabit neden, HTTP durum kodu ve hata türünün adı yazılır; cümle, yanıt, ad ve anahtar yazılmaz.
- **Güvenlik başlıkları:** frontend bütün yanıtlara (proxy yanıtları dahil) `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN` (tarayıcı testleri aynı adresten iframe kullanır, `DENY` yapılmaz) ve `Referrer-Policy: same-origin` ekler; Production'da HSTS da eklenir (`Security/SecurityHeaders.cs`).
- Güvenlik kuralı eklenince ya da değişince ilgili koruma geçici olarak bozulur, testin başarısız olduğu görülür, sonra kod geri alınır. Test yine geçiyorsa eksik durum eklenir. Birden çok koruma, geçici klasördeki kopyalarda paralel denenebilir. Kopya `git ls-files -co --exclude-standard backend` listesinden alınır; böylece gizli değer dosyası kopyalanmaz.

## Git

- Kullanıcı açıkça onay vermeden hiçbir branch üzerinde commit, push, merge yapılmaz ve PR açılmaz. Onay her işlem için ayrı alınır; bir kez verilen onay sonrakileri kapsamaz.
- Commit mesajları sade Türkçeyle, yazılımcı olmayan birinin anlayacağı biçimde yazılır: sonuç başlığı, neden, ne değişti, etkisi. `feat:`/`fix:` gibi ön ek kullanılmaz (eski commit'lerdeki biçim örnek alınmaz). Ayrıntı: kişisel `plain-turkish-commits` becerisi.
- Bu kural Superpowers planları ve becerileri (writing-plans, executing-plans, subagent-driven-development, finishing-a-development-branch vb.) için de geçerlidir. Planda "Commit" adımı olsa bile kullanıcıya sorulmadan commit atılmaz.
- "Merge et" isteği PR demektir: PR sayfası açılır, PR'ı kullanıcı oluşturup merge eder. Main'e doğrudan push yalnızca kullanıcı açıkça "doğrudan merge" derse yapılır.
- `gh` kurulu değil. PR için `https://github.com/sevgiiaykir/ritma/compare/main...<dal>?quick_pull=1&title=…&body=…` adresi tarayıcıda açılır, PR'ı kullanıcı oluşturur. Bu da ayrı onayla yapılır. Açıklama PowerShell'de dosyadan UTF-8 okunur, başlık ve açıklama `[uri]::EscapeDataString` ile kodlanır, adres `Start-Process` ile açılır. Başlıktaki Türkçe karakterler `[char]0x…` ile yazılır. Adres 8.000 karakteri geçerse açılmaz, açıklama kısaltılır (bu sınır bir önlemdir, test edilmedi).
- `main`'e merge Azure'a otomatik yayın başlatır; merge onayı aynı zamanda yayın onayıdır.

## Bilinen sorunlar

- Dört E2E grubu başsız Edge'de birlikte çalışınca bazen bir istek "Failed to fetch" ile düşüyor. **Kök nedeni henüz bilinmiyor**; uygulama mantığından kaynaklandığına dair bulgu yok ve çözülmüş sayılmamalı. Hata kodunu (`net::ERR_…`) görmek için Edge `--enable-logging=stderr` ile çalıştırılır.
- Frontend `ProxyTests.Method_IsPreserved` yaklaşık 3 çalıştırmada bir "IServerAddressesFeature.Addresses cannot be modified after the server has started" hatasıyla düşüyor. Hata uygulama kodundan değil test altyapısından (`FrontendFactory`) geliyor; test tekrar çalıştırılır. Düzeltilmedi.
- Azure MCP (`azure-dnx`) ile 2026-12-13 oturumunda, bu abonelikte görülenler (kalıcı kısıt olduğu doğrulanmadı): `tenant` verilmeyince abonelik listesi boş geldi. `appservice_webapp_get` kota durdurmasını `Running` gösterdi; durum portalda okunur. `arm` araçları "unexpected error" verdi, App Service tanılamaları boş tablo döndürdü. `appservice_webapp_settings_get-appsettings` ayar değerlerini (bağlantı değeri dahil) döndürür, kullanılmaz.
- Azure F1'de iki uygulama ilk yayından sonra `QuotaExceeded` (403) durumuna geçti; görünen CPU, bellek ve veri kullanımı sınırların çok altındaydı. Bağlantı değerindeki tırnaklar kaldırıldıktan sonra 2026-12-18'de iki uygulama da çalışıyordu. **Kota durumunun kök nedeni doğrulanmadı.** Ayrıntı: `docs/deployment/azure-session-handoff.md`.
- Azure'da `ConnectionStrings__Ritma` tırnaksız ve `Host=…;Database=…;Username=…;Password=…;SSL Mode=Require` biçiminde girilir; tırnaklı değer ya da `postgresql://` adresi API'nin açılmasını engeller.
- Azure MCP sorgularında `tenant` parametresi verilmelidir; tenant ID portalda (Microsoft Entra ID → Overview) bulunur ve gizli değer değildir.

## Yasaklar

- **Claude `.env` dosyasını okumaz, değiştirmez, içeriğini komutla göstermez.** Gizli değerler (ör. veritabanı bağlantısı) yalnızca kullanıcıdadır. Gereken değişkenler `.env.example` içinde örnek değerle tutulur; bu dosya okunabilir ve depoya eklenir. Kural `.claude/settings.json` (Read/Edit yasakları) ve `.claude/hooks/block-env-read.sh` (Bash/PowerShell komutları) ile uygulanır; bu yasaklar gevşetilmez. Bir değerin doğru girildiğini görmek gerekirse kullanıcıdan uygulamayı çalıştırıp sonucu söylemesi istenir.
  - Kanca metne bakar: komut satırında (commit mesajı, `grep` deseni, not dahil) `.env` geçerse komut durur. Böyle metinlerde "gizli değer dosyası" denir ya da metin önce dosyaya yazılır. Arama için Grep/Glob araçları kullanılır (Glob, git'in yok saydığı `.env`'i listelemez). Kancayı atlatmaya çalışılmaz (ör. adı parçalayarak yazmak); otomatik mod bunu engeller.

- Frontend'de HTML, CSS ve JavaScript dışında bir şey kullanılmaz: React, Vue, Tailwind, Bootstrap, jQuery, TypeScript, Sass gibi kütüphane, çerçeve veya dil eklenmez.
- npm, `package.json`, derleme araçları (Vite, Webpack vb.) eklenmez.
- Backend'de ve frontend sunucusunda yukarıda listelenen test paketleri ve `Ritma.Infrastructure`'daki `Npgsql` dışında NuGet paketi eklenmez.
- Türkçe dosya adı kullanılmaz.
