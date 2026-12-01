# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Proje Özeti

Ritma; danışman, koç, eğitmen, diyetisyen gibi serbest çalışan hizmet sağlayıcılar için bir randevu ve müşteri takip sistemi. Projede üç parça var:

- **Backend API** (`backend/`): sağlayıcı kaydı ve girişi, müşteriler, randevular, çalışma saatleri ve danışanın linkten randevu alıp iptal etmesi. Veriler şimdilik bellekte durur; sunucu yeniden başlayınca silinir.
- **Web** (`web/`):
  - Tanıtım sayfası (`/`).
  - Sağlayıcı paneli (`/app/`): **Bugün**, **Müşteriler**, **Takvim** (haftalık ve aylık), **Ayarlar** sekmeleri.
  - Danışan sayfaları: rezervasyon (`/r/{slug}`) ve iptal (`/r/iptal/{token}`).
- **Mobil** (`mobile/`): ileride yapılacak, henüz yok. API bu yüzden istemciden bağımsız tasarlanır.

Kullanıcıyla Türkçe konuşulur. Kullanıcının gördüğü bütün metinler (API hata mesajları dahil) Türkçedir. Tanıtım sayfasına henüz verilemeyecek sözler (ücretsiz kullanım, tarih vb.) yazılmaz.

Tasarım belgeleri ve uygulama planları `docs/superpowers/` altındadır.

## Depo yapısı

> **Geçici not (Görev 7'de kaldırılacak):** `web/` klasörü artık yok. HTML ve JS dosyaları `frontend/src/Ritma.Frontend/wwwroot/`, CSS dosyaları aynı yerdeki `css/` klasöründedir. Aşağıda `web/` geçen yollar buna göre okunur. Plan: `docs/superpowers/plans/2026-11-30-frontend-architecture.md`.

```
backend/
  Ritma.sln
  Ritma.http                  API'yi elle denemek için örnek istekler
  src/Ritma.Core/             modeller ve iş kuralları; ASP.NET Core türü kullanmaz
  src/Ritma.Infrastructure/   bellek içi depolar, demo verisi
  src/Ritma.Api/              Minimal API uç noktaları, giriş, web/ klasörünün statik sunumu
  tests/Ritma.Core.Tests/
  tests/Ritma.Api.Tests/
web/
  index.html, styles.css, signup-form.js   tanıtım sayfası
  shared/                     ortak tema (theme.css, :root renkleri), ui.css ve JS yardımcıları (api, dates, dom, format)
  app/                        sağlayıcı paneli (ES modülleri)
  r/                          danışanın rezervasyon ve iptal sayfaları (ES modülleri)
  tests/                      tarayıcıda açılan test sayfaları
docs/superpowers/             tasarım belgeleri ve planlar
```

### Tanıtım sayfası (`web/index.html`)

Yukarıdan aşağıya: **Hero** (`.hero`), **Tanıdık geldi mi?** (`.problem`, mesajlaşma baloncukları; gerçek bir uygulamayı taklit etmez, logo veya marka kullanılmaz), **Nasıl çalışır?** (`.steps`), **Kimler için?** (`.audience`), **Erken erişim** (`.signup`, `id="erken-erisim"`), **Alt bilgi** (`.footer`).

- `signup-form.js` klasik script olarak kalır (ES modülü değil), böylece sayfa diskten açıldığında da çalışır. Formu sayfadan ayrılmadan gönderir. Sonucu formun altında (`.signup__status`) ya da form yerine teşekkür mesajıyla gösterir. Fonksiyonlarını test için `window.RitmaSignup` altında açar.
- Erken erişim formu backend'e bağlı değildir. Form servisi seçilince `.signup__form` öğesinin `action` değerine servisin `https://` adresi yazılır. Adres boşken form gönderilirse "Kayıt henüz açık değil" mesajı gösterilir.

## Teknoloji

- **Backend:** C# / .NET 10, ASP.NET Core Minimal API. NuGet'ten yalnızca şu test paketleri alınır: `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `Microsoft.AspNetCore.Mvc.Testing`. Uygulama kodunda dış paket kullanılmaz. Parola karması, çerezle giriş ve istek sınırlama ASP.NET Core'un kendi parçalarından gelir.
- **Web:** yalnızca HTML, CSS ve JavaScript. Panel ve danışan sayfalarında ES modülleri (`<script type="module">`) kullanılır, çünkü bu sayfalar sunucu üzerinden açılır.
- Yazı tipleri Google Fonts'tan gelir: başlıklarda Fraunces, metinlerde Inter.

## Komutlar

- **Sunucular (iki terminal):** `dotnet run --project backend/src/Ritma.Api` (API, 5028) ve `dotnet run --project frontend/src/Ritma.Frontend` (sayfalar, 5030). Uygulama `http://localhost:5030` adresinden açılır, frontend `/api` isteklerini API'ye iletir. API, Görev 6'ya kadar `Web:RootPath` ile sayfaları da sunar.
- **Demo hesabı** (yalnızca Development ortamında yüklenir): `demo@ritma.local` / `demo1234`. Rezervasyon linki: `/r/demo-danisman`.
- **Backend testleri:** `dotnet test backend/Ritma.sln`.
- **Frontend testleri:** `dotnet test frontend/Ritma.Frontend.sln`.
- **Web testleri:** test sayfaları tarayıcıda açılır, en altta "N/N geçti" yazar. Başsız çalıştırmak için (Git Bash; `msedge` PATH'te değildir): `"/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe" --headless=new --disable-gpu --user-data-dir="$(cygpath -m "$(mktemp -d)")" --virtual-time-budget=5000 --dump-dom "<adres>"` ve çıktıda `id="summary"` aranır. `--dump-dom` iframe içeriğini göstermez; başarısız testler `li.fail` satırlarında okunur.
  - `web/tests/signup-form.test.html`: dosyadan açılabilir.
  - `web/tests/shared.test.html`: sunucu üzerinden açılır (`/tests/shared.test.html`).
  - `web/tests/panel.e2e.html`: sunucu açıkken uçtan uca testler. Parametreler: `suite=today,clients,calendar,booking` ve `w=` (iframe genişliği, varsayılan 1280; mobil için `w=360`). Daha uzun bir `--virtual-time-budget` (ör. 60000) gerekir. `suite` verilmezse yalnızca `today` çalışır. Temizlik randevuları silmez, iptal eder; eklenen müşteriler sunucu kapanana kadar kalır. `today` testleri için bugün 17:00–23:30 arasında 60 dakikalık boş bir aralık gerekir.
- **Test için ayrı sunucular (ayrı arka plan görevlerinde):** 5028/5030'daki geliştirme sunucularıyla çakışmaz; demo hesabı yalnızca Development'ta yüklenir.
  - API: `ASPNETCORE_ENVIRONMENT=Development Frontend__BaseUrl=http://localhost:5098 dotnet run --project backend/src/Ritma.Api --no-launch-profile --urls http://localhost:5099`
  - Frontend: `ASPNETCORE_ENVIRONMENT=Development Api__BaseUrl=http://localhost:5099 dotnet run --project frontend/src/Ritma.Frontend --no-launch-profile --urls http://localhost:5098`
- **Sunucunun hazır olmasını beklemek (Git Bash):** `curl -s --retry 30 --retry-delay 1 --retry-connrefused -o /dev/null -w "%{http_code}\n" http://localhost:5099/`. `200` dönünce testler başlatılır.
- **Sunucuyu durdurmak:** Önce sürecin gerçekten Ritma sunucusu olduğu doğrulanır (PID, komut satırında `Ritma.Api` ya da `Ritma.Frontend`, dinlediği port). Önce normal kapatma denenir (`taskkill /PID <pid>`, `/F` olmadan). Sunucu konsol uygulaması olduğu için bu reddedilirse ve kapatmak gerçekten gerekiyorsa yalnızca o PID `/F` ile kapatılır; `/T` kullanılmaz. Başka uygulamaların süreçlerine (diğer .NET, MSBuild, Visual Studio, Windows) dokunulmaz.
  - PID, Git Bash'te `netstat -ano | grep ":5099" | grep LISTEN` ile bulunur; PowerShell'de `Get-CimInstance Win32_Process -Filter "ProcessId=<pid>" | Format-List Name,CommandLine` ile doğrulanır (süreç adı `Ritma.Api.exe` ya da `Ritma.Frontend.exe`; frontend test sunucusunun portu 5098). `/F` ile kapatılan sunucunun arka plan görevi "failed" (çıkış kodu 1) görünebilir; kapatma bilerek yapıldıysa bu tek başına hata sayılmaz.
- **İstek logu:** `env "Logging__LogLevel__Microsoft.AspNetCore.Hosting.Diagnostics=Information" dotnet run …`. Adında nokta olan değişken Bash'te `VAR=x` biçimiyle verilemez.

## Kurallar

- **Dosya, klasör, sınıf ve uç nokta adları İngilizce olur** (ör. `signup-form.js`, `images/`). Kullanıcının gördüğü yazılar Türkçe kalır.
- CSS sınıf adları mevcut düzene uyar: `bolum__parca` biçiminde, İngilizce (ör. `hero__title`, `booking__day`).
- Yeni renkler doğrudan yazılmaz; `:root` değişkeni olarak eklenir. Genel renkler `web/shared/theme.css`, panel ve rezervasyona özgü olanlar (randevu durumları vb.) `web/shared/ui.css` içindedir. Butonlar ortak `.button` sınıfını kullanır.
- Sayfalar mobilde de düzgün görünmeli ve klavyeyle kullanılabilmeli.
- `Ritma.Core` ASP.NET Core türü kullanmaz. Depo arayüzleri Core'da, uygulamaları Infrastructure'dadır.
- Bir sağlayıcı yalnızca kendi verisini görebilir. Aynı saate iki randevu yazılamaz. İptal linkleri tahmin edilemez olmalıdır.
- Tarih ve saatler İstanbul'a göre yorumlanır: backend'de `RitmaTime` ve `TimeProvider` (`DateTime.Now` değil), web'de `shared/dates.js` kullanılır. API'ye gönderilen tarih-saatte ofset zorunludur (ör. `+03:00`).
- Randevu çakışma kontrolü ve kayıt aynı `IProviderLock` kilidi içinde yapılır.
- Servisler `Result<T>` döner; API hataları `Problems` ile `{ title, status, errors?, detail? }` biçiminde verilir. İstekteki tarih ve saatler metin olarak alınıp `InputParsing` ile ayrıştırılır.
- `/api` altındaki POST/PUT istekleri gövde boş olsa da JSON olmalıdır, yoksa 415 döner (CSRF koruması). Web'de istekler `shared/api.js` ile yapılır.
- Kayıt, giriş ve linkten randevu alma IP başına ortak bir istek sınırına tabidir (`RateLimiting:PermitPerMinute`: varsayılan 10, Development'ta 120); aşılırsa 429 döner.
- API testleri `RitmaFactory` ile "Testing" ortamında çalışır: saat 2026-12-01 09:00'a (+03:00) sabittir, demo verisi yüklenmez. Bunun dışında bir ortam ya da istek sınırı gerekiyorsa factory'den türetilir.
- E2E testleri oluşturdukları veriyi `trackAppointment()` ya da `onCleanup()` ile kaydeder; her grubun sonunda geri alınır. Önceki testin ürettiği değere `needs()` ile bağlanılır.
- DOM'da içerik değiştirmek için `web/shared/dom.js` içindeki `fill()` kullanılır; yerleşik `append()` `null` değerini "null" metni olarak yazar.
- `web/r/` altındaki dosyalar uzantılı olur; uzantısız adlar `/r/{slug}` rotasına düşer.
- Belirsiz yeni isteklerde `brainstorming` dahil diğer becerilerden önce `refine-prompt` kullanılır.
- `bookingUrl` ve `cancelUrl`, isteğin `Host` değerinden değil, API'nin `Frontend:BaseUrl` ayarından üretilir. Bu ayar ve frontend'in `Api:BaseUrl` ayarı zorunludur, eksik ya da geçersizse ilgili uygulama başlamaz.
- API, kullanıcının IP ve HTTPS bilgisini yalnızca güvenilen proxy'den alır. Frontend başka bir sunucudaysa IP'si `ForwardedHeaders:KnownProxies` **listesine** eklenir (ör. `ForwardedHeaders__KnownProxies__0=10.0.0.5`). `IPAddress.TryParse`, `010.0.0.5` değerini `8.0.0.5` olarak okur; bu yüzden geçersiz ya da eksik IP'lerde API başlamaz, bu kontrol gevşetilmez.
- Güvenlik kuralı eklenince ya da değişince ilgili koruma geçici olarak bozulur, testin başarısız olduğu görülür, sonra kod geri alınır. Test yine geçiyorsa eksik durum eklenir.

## Git

- Kullanıcı açıkça onay vermeden hiçbir branch üzerinde commit, push, merge yapılmaz ve PR açılmaz. Onay her işlem için ayrı alınır; bir kez verilen onay sonrakileri kapsamaz.
- Bu kural Superpowers planları ve becerileri (writing-plans, executing-plans, subagent-driven-development, finishing-a-development-branch vb.) için de geçerlidir. Planda "Commit" adımı olsa bile kullanıcıya sorulmadan commit atılmaz.
- `gh` kurulu değil. PR için `https://github.com/sevgiiaykir/ritma/compare/main...<dal>?quick_pull=1&title=…&body=…` adresi tarayıcıda açılır, PR'ı kullanıcı oluşturur. Bu da ayrı onayla yapılır. Açıklama PowerShell'de dosyadan UTF-8 okunur, başlık ve açıklama `[uri]::EscapeDataString` ile kodlanır, adres `Start-Process` ile açılır. Başlıktaki Türkçe karakterler `[char]0x…` ile yazılır. Adres 8.000 karakteri geçerse açılmaz, açıklama kısaltılır (bu sınır bir önlemdir, test edilmedi).

## Bilinen sorunlar

- Dört E2E grubu başsız Edge'de birlikte çalışınca bazen bir istek "Failed to fetch" ile düşüyor. **Kök nedeni henüz bilinmiyor**; uygulama mantığından kaynaklandığına dair bulgu yok ve çözülmüş sayılmamalı. Hata kodunu (`net::ERR_…`) görmek için Edge `--enable-logging=stderr` ile çalıştırılır.

## Yasaklar

- Web tarafında HTML, CSS ve JavaScript dışında bir şey kullanılmaz: React, Vue, Tailwind, Bootstrap, jQuery, TypeScript, Sass gibi kütüphane, çerçeve veya dil eklenmez.
- npm, `package.json`, derleme araçları (Vite, Webpack vb.) eklenmez.
- Backend'de yukarıda listelenen test paketleri dışında NuGet paketi eklenmez.
- Türkçe dosya adı kullanılmaz.
