# Ritma backend ve web paneli: tasarım

Tarih: 2026-11-29

## Amaç ve neden

Ritma'nın asıl ürünü kurulacak. Ritma'yı kullanan hizmet sağlayıcı (diyetisyen, koç, eğitmen, danışman) randevularını ve müşterilerini tek yerden yönetecek. Danışanları da paylaşılan bir linkten kendi randevularını alabilecek. Bu sayede WhatsApp üzerinden saat pazarlığı ve "gelemiyorum" mesajları azalacak.

Bu turda **backend API** ve onu kullanan **basit bir web paneli** kurulacak. Mobil uygulama ileride yapılacak. Bu yüzden API, hangi istemci bağlanırsa bağlansın kullanılabilecek şekilde tasarlanacak.

## Hedefler

- Sağlayıcı kayıt olur, giriş ve çıkış yapar. Birden fazla sağlayıcı olabilir, her biri yalnızca kendi verisini görür.
- Sağlayıcı giriş yapınca o günün randevularını görür. Panelde sekmeler var: **Bugün**, **Müşteriler**, **Takvim** (haftalık ve aylık), **Ayarlar**.
- Sağlayıcı arama çubuğundan kayıtlı müşterisini arar ya da yeni müşteri ekler. Takvimden gün seçer, başlangıç ve bitiş saatini kendisi belirler ve randevuyu müşteriye bağlar.
- Çakışan bir randevu varsa sistem uyarır ve kaydetmez.
- İptal edilen randevunun saati yeniden boşalır.
- Randevu durumu: Planlandı, Geldi, Gelmedi, İptal.
- Sağlayıcı haftalık çalışma saatlerini ve seans süresini belirler. Danışan, sağlayıcının rezervasyon linkinden boş bir saat seçip randevu alır.
- Randevu alan danışan kendine özel bir iptal linki alır ve randevuyu oradan iptal edebilir.

## Hedef olmayanlar (bu tur)

- Gerçek veritabanı. Veriler bellekte durur, sunucu yeniden başlayınca silinir.
- Google ile giriş. Sonra eklenecek, giriş katmanı buna izin verecek şekilde kurulur.
- Mobil uygulama ve mobil için token ile giriş.
- Gerçek SMS ya da e-posta (hatırlatma, onay).
- Müşteri notları, birden fazla hizmet türü, danışan hesabı, parola sıfırlama, canlıya alma.

## Başarısızlık sayılır

- Bir sağlayıcının başka bir sağlayıcının müşteri ya da randevu verisini görebilmesi ya da değiştirebilmesi.
- Aynı saate iki randevu yazılabilmesi (panelden, linkten ya da ikisi aynı anda).
- İptal edilmiş bir randevunun saatinin dolu görünmeye devam etmesi.
- Tahmin edilebilir bir iptal linki.
- Panelin klavyeyle kullanılamaması ya da mobil tarayıcıda bozulması.

## Yaklaşımlar

1. **Seçilen: ASP.NET Core Minimal API (.NET 10) + saf HTML/CSS/JS web.** Bu bilgisayarda kurulu tek backend ortamı .NET 10. Web tarafı mevcut tanıtım sayfasıyla aynı dili korur (koyu tema, Fraunces/Inter, `bolum__parca` sınıfları).
2. Blazor: Tek dil (C#) avantajı var ama mevcut HTML/CSS/JS yapısından kopar ve daha ağırdır. Seçilmedi.
3. Node.js + Express: Kurulum gerektirir. Proje kuralları npm'i yasakladığı için kurallarda daha büyük bir değişiklik gerekir. Seçilmedi.

## Kısıtlar

- Backend: C# / .NET 10, ASP.NET Core Minimal API. NuGet'ten dışarıdan yalnızca şu paketler alınır: `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `Microsoft.AspNetCore.Mvc.Testing`. Uygulama kodunda dış paket kullanılmaz. Parola karma aracı (`PasswordHasher<T>`), çerez ile giriş ve istek sınırlama (rate limiting) ASP.NET Core'un kendi parçalarından gelir.
- Web: Yalnızca HTML, CSS, JavaScript. npm, `package.json`, derleme aracı ve çerçeve kullanılmaz. Panelde ES modülleri (`<script type="module">`) kullanılabilir, çünkü panel sunucu üzerinden açılır.
- Dosya, klasör, sınıf ve uç nokta adları İngilizce olur. Kullanıcının gördüğü bütün metinler (API hata mesajları dahil) Türkçe olur.
- Yeni renkler `:root` değişkeni olarak eklenir. Sayfalar mobilde düzgün görünür ve klavyeyle kullanılabilir.
- `CLAUDE.md` içindeki Git kuralı geçerlidir: commit, push, merge ve PR yalnızca kullanıcının açık onayıyla yapılır.

## Depo yapısı

```
Ritma/
├── backend/
│   ├── Ritma.sln
│   ├── Ritma.http                      ← API'yi elle denemek için örnek istekler
│   ├── src/
│   │   ├── Ritma.Api/                  ← uç noktalar, giriş, ayarlar, statik dosya sunumu
│   │   ├── Ritma.Core/                 ← modeller, iş kuralları (dış bağımlılık yok)
│   │   └── Ritma.Infrastructure/       ← bellek içi depolar, demo verisi
│   └── tests/
│       ├── Ritma.Core.Tests/
│       └── Ritma.Api.Tests/
├── web/
│   ├── index.html, styles.css, signup-form.js   ← tanıtım sayfası (kökten buraya taşınır)
│   ├── shared/                         ← panel ve rezervasyon sayfalarının ortak CSS/JS'i
│   ├── app/                            ← sağlayıcı paneli
│   ├── r/                              ← danışanın rezervasyon ve iptal sayfaları
│   └── tests/                          ← tarayıcıda açılan test sayfaları (signup-form.test.html dahil)
├── mobile/                             ← ileride (bu turda oluşturulmaz)
├── docs/
└── CLAUDE.md
```

- **Ritma.Core:** Saf C#. Hiçbir ASP.NET Core türü kullanmaz. Mobil uygulama .NET ile yazılırsa bu katman paylaşılabilir.
- **Ritma.Infrastructure:** Core'daki depo arayüzlerinin bellek içi uygulamaları burada olur. Veritabanına geçişte yalnızca bu katman değişir.
- **Ritma.Api:** Core'u ve Infrastructure'ı birbirine bağlar.

## Çalıştırma ve sunum

- `dotnet run --project backend/src/Ritma.Api` komutu tek bir sunucu başlatır. Bu sunucu hem API'yi hem de `web/` klasörünü statik dosya olarak sunar. Panel ve API aynı adreste olduğu için CORS gerekmez ve çerezle giriş güvenli çalışır.
- `web/` klasörünün yeri ayarlardan okunur (`Web:RootPath`). Varsayılan değer, depo içindeki `web/` klasörünü gösteren göreli yoldur.

| Adres | İçerik |
|---|---|
| `/` | Tanıtım sayfası (`web/index.html`) |
| `/app/` | Panel. Giriş yapılmamışsa `/app/login.html` sayfasına yönlendirir. |
| `/app/login.html`, `/app/register.html` | Giriş ve kayıt sayfaları |
| `/r/{slug}` | Danışanın rezervasyon sayfası (`web/r/index.html`'e yönlenir) |
| `/r/iptal/{token}` | Danışanın iptal sayfası (`web/r/cancel.html`'e yönlenir) |
| `/api/...` | JSON API |

- `dotnet test backend/Ritma.sln` tüm .NET testlerini çalıştırır.

## Veri modeli (Ritma.Core)

**Provider (sağlayıcı)**
- `Id` (Guid)
- `Email`: benzersiz, büyük-küçük harf duyarsız karşılaştırılır.
- `DisplayName`
- `PasswordHash`
- `Slug`: benzersiz. Addan üretilir, Türkçe karakterler sadeleştirilir ("Ayşe Yılmaz" → `ayse-yilmaz`). Aynısı varsa sonuna `-2`, `-3` eklenir.
- `SessionLengthMinutes`: varsayılan 50, izin verilen aralık 10–240.
- `WorkingHours`: Haftanın her günü için ya kapalı ya da tek bir `{Start, End}` aralığı (`TimeOnly`). Varsayılan: Pazartesi–Cuma 09:00–17:00.
- `CreatedAt`

**Client (müşteri)**
- `Id`, `ProviderId`
- `FullName`: zorunlu.
- `Phone`: zorunlu. Normalize edilmiş biçimde saklanır (aşağıya bakın). Aynı sağlayıcı içinde benzersizdir.
- `Email`: isteğe bağlı.
- `BirthDate` (`DateOnly?`) ve `Gender` (`Female`, `Male`, `Unspecified` ya da boş): Panelden eklenirken zorunlu. Linkten oluşan müşteride boş kalır ve listede "bilgileri eksik" olarak işaretlenir.
- `CreatedAt`

**Appointment (randevu)**
- `Id`, `ProviderId`, `ClientId`
- `Start`, `End` (`DateTimeOffset`)
- `Status`: `Scheduled`, `Attended`, `NoShow`, `Cancelled`
- `Source`: `Panel` ya da `BookingLink`
- `CancelToken`: 32 rastgele bayt, base64url biçiminde. Kriptografik rastgele üreteçle üretilir.
- `CancelledAt`, `CancelledBy` (`Provider` / `Client`)
- `CreatedAt`

## İş kuralları

- **Saat dilimi:** Bütün tarih ve saatler `Europe/Istanbul` saat dilimine göre yorumlanır. "Bugün", "geçmiş" ve boş saat hesabı bu dilime göre yapılır. Saat, testlerde sabitlenebilsin diye `TimeProvider` üzerinden alınır.
- **Telefon:** Yalnızca Türkiye cep telefonu kabul edilir. Rakam dışındaki karakterler atılır. Kabul edilen biçimler:
  - `5XXXXXXXXX` (10 hane)
  - `05XXXXXXXXX` (11 hane)
  - `905XXXXXXXXX` (12 hane)

  Hepsi `+905XXXXXXXXX` biçiminde saklanır. Diğer biçimler 400 hatası alır: "Geçerli bir cep telefonu numarası girin."
- **Randevu süresi:** `End`, `Start`'tan sonra olmalı. Randevu aynı gün içinde başlayıp bitmeli. Süre en az 5 dakika, en çok 8 saat. Panelde saatler 5 dakikalık adımlarla seçilir.
- **Çakışma:**
  - Aynı sağlayıcının iptal edilmemiş iki randevusu çakışamaz. Ölçüt: `a.Start < b.End && a.End > b.Start`. Art arda randevular (biri bitince öteki başlıyor) çakışma sayılmaz.
  - Çakışma olursa 409 döner. Yanıtta çakışan randevunun saati ve müşteri adı bulunur, panel bunu uyarı olarak gösterir.
  - Kontrol ve kayıt, sağlayıcı başına bir kilit içinde birlikte yapılır. Böylece aynı anda gelen iki istekten yalnızca biri kazanır.
- **Panelden randevu:**
  - Çalışma saatleri dışına da eklenebilir; sağlayıcının kendi kararıdır.
  - Geçmiş bir tarihe de eklenebilir (kayıt tutmak için).
  - Yalnızca çakışma ve süre kuralları uygulanır.
- **Randevu düzenleme:**
  - Yalnızca `Scheduled` durumundaki randevu düzenlenebilir. Saat ya da müşteri değiştirilebilir; çakışma kontrolünde randevunun kendisi hesaba katılmaz.
  - `Attended`, `NoShow` ve `Cancelled` randevular düzenlenemez (409, "Bu randevu artık düzenlenemiyor."). Yeniden almak için yeni randevu oluşturulur.
- **Durum geçişleri:**
  - `Scheduled` → `Attended` ya da `NoShow`: Yalnızca `Start` geçmişteyse yapılabilir.
  - `Scheduled` → `Cancelled`: Her zaman yapılabilir.
  - `Attended` ile `NoShow` arasında geçiş yapılabilir (yanlış işaretlemeyi düzeltmek için).
  - `Cancelled` durumundan çıkış yoktur.
  - İptal edilen randevu çakışma ve boş saat hesabına katılmaz, yani saati boşalır.
- **Boş saatler (rezervasyon linki):**
  - Bugünden itibaren 14 gün için, her günün çalışma aralığı başlangıçtan itibaren seans süresi adımlarıyla bölünür. Aralığın dışına taşan son parça atılır.
  - Şu saatler listeden çıkarılır:
    - İptal edilmemiş bir randevuyla çakışan saatler.
    - Şu andan en az 60 dakika sonra başlamayan saatler.
- **Linkten randevu alma:**
  - İstekte `slug`, `start`, `fullName`, `phone` ve isteğe bağlı `email` bulunur. (2026-12-18 değişikliği: e-posta artık zorunlu değil.)
  - Sunucu, gelen `start` değerinin o an hâlâ boş saatler arasında olduğunu yeniden hesaplar. Değilse 409 döner: "Bu saat az önce doldu, lütfen başka bir saat seçin."
  - Müşteri eşleştirme danışman + normalize edilmiş telefon + sadeleştirilmiş tam ad (`TextFolding.Fold`: büyük-küçük harf, Türkçe karakter ve boşluk farkı yok sayılır) ile yapılır (2026-12-18 değişikliği; ayrıntı `docs/testing/live-test-plan.md`):
    - Eşleşen müşteri varsa randevu ona bağlanır. Müşterinin kaydı (ad, e-posta) değiştirilmez.
    - Eşleşen yoksa (aynı telefonla farklı adlı biri olsa da) yeni müşteri oluşur (`BirthDate` ve `Gender` boş, e-posta formdaki değer). Formda yazılan ad ve e-posta her durumda randevuda (`BookedName`, `BookedEmail`) saklanır.
  - `End` = `Start` + seans süresi. `Source` = `BookingLink`.
  - Yanıtta iptal linki (`/r/iptal/{token}`) döner.
- **Danışanın iptali:**
  - Randevu `Scheduled` durumundaysa ve başlangıcı gelecekteyse iptal edilir. Yoksa 409 döner: "Bu randevu artık iptal edilemiyor."
  - Bilinmeyen anahtar 404 döner.

## API (Ritma.Api)

Bütün uç noktalar JSON alıp JSON döndürür. Hatalar `ProblemDetails` biçiminde döner ve `title` alanı Türkçedir. Doğrulama hatalarında `errors` sözlüğü alan adı → Türkçe mesaj eşlemesini içerir.

Giriş gerektiren uç noktalar oturum yoksa 401 döner (yönlendirme yapmaz). Başka bir sağlayıcıya ait bir kaynak istendiğinde, kaynağın varlığı belli olmasın diye 404 döner.

**Giriş**

| Yöntem ve yol | Açıklama |
|---|---|
| `POST /api/auth/register` | `{email, password, displayName}`. Parola en az 8 karakter olmalı. Başarılı kayıt oturumu da açar. E-posta zaten kayıtlıysa 409. |
| `POST /api/auth/login` | `{email, password}`. Hatalı bilgide 401 ve "E-posta veya parola hatalı." |
| `POST /api/auth/logout` | Oturumu kapatır. |
| `GET /api/auth/me` | `{id, email, displayName, slug}` |

**Ayarlar**

| Yöntem ve yol | Açıklama |
|---|---|
| `GET /api/settings` | `{sessionLengthMinutes, workingHours, bookingUrl}` |
| `PUT /api/settings` | `{sessionLengthMinutes, workingHours}` |

**Müşteriler**

| Yöntem ve yol | Açıklama |
|---|---|
| `GET /api/clients?query=` | Ad ya da telefon içinde arar. Büyük-küçük harf ve Türkçe karakter duyarsızdır (`ı/i`, `ş/s` vb. sadeleştirilir). Telefonda yalnızca rakamlar karşılaştırılır. En çok 50 sonuç, ada göre sıralı. |
| `POST /api/clients` | `{fullName, phone, birthDate?, gender?, email?}`. Aynı telefon ve sadeleştirilmiş ad kayıtlıysa 409 ve mevcut müşterinin kimliği döner. Aynı telefonla farklı ad kabul edilir; yanıttaki `sharesPhone` bunu bildirir. |
| `GET /api/clients/{id}` | Müşteri ve randevuları (geçmiş ve gelecek). |
| `PUT /api/clients/{id}` | Müşteri bilgilerini günceller. |

**Randevular**

| Yöntem ve yol | Açıklama |
|---|---|
| `GET /api/appointments?from=&to=` | Verilen tarihler arasındaki randevular (`DateOnly`, iki uç dahil). Müşteri adıyla birlikte döner. Bugün, haftalık ve aylık görünümlerin hepsi bunu kullanır. İptaller de döner, panel bunları soluk gösterir. |
| `POST /api/appointments` | `{clientId, start, end}`. Çakışmada 409. |
| `PUT /api/appointments/{id}` | `{clientId, start, end}` |
| `POST /api/appointments/{id}/status` | `{status}`. Kurallara aykırı geçişte 409. |

**Herkese açık (giriş gerektirmez)**

| Yöntem ve yol | Açıklama |
|---|---|
| `GET /api/public/providers/{slug}` | `{displayName, sessionLengthMinutes}` |
| `GET /api/public/providers/{slug}/slots` | `[{date, starts: [ ... ]}]` (14 gün) |
| `POST /api/public/providers/{slug}/bookings` | `{start, fullName, phone, email?}` → `{start, end, cancelUrl}` |
| `GET /api/public/bookings/{token}` | `{providerName, start, end, status, canCancel}` |
| `POST /api/public/bookings/{token}/cancel` | Randevuyu iptal eder. |

**Tarih ve saat biçimi:** API saatleri `+03:00` ofsetli ISO 8601 biçiminde alır ve döndürür (`2026-12-01T10:00:00+03:00`). Tarihler `YYYY-MM-DD` biçimindedir.

## Güvenlik

- **Çerez:** ASP.NET Core'un çerezle giriş sistemi kullanılır. Çerez `HttpOnly` ve `SameSite=Lax`'tır; HTTPS'te `Secure` olur. Oturum 7 gün geçerlidir ve kayan süreyle uzar.
- **CSRF:** Durum değiştiren bütün uç noktalar yalnızca `Content-Type: application/json` gövdesini kabul eder (`POST /api/auth/logout` ve `.../cancel` gibi gövdesiz istekler dahil, bunlarda boş `{}` gönderilir). Başka bir siteden gelen bir form ya da basit istek bunu gönderemez. Bu kural ve `SameSite=Lax` birlikte koruma sağlar.
- **Parola:** `PasswordHasher<Provider>` ile saklanır.
- **İstek sınırlama:** `register`, `login` ve linkten randevu alma uç noktalarında IP başına dakikada 10 istek. Aşılırsa 429 ve "Çok fazla deneme yaptınız, lütfen biraz bekleyin." mesajı döner.
- **Veri ayrımı:** Sağlayıcı kimliği her zaman oturumdan alınır, istek gövdesinden alınmaz. Bütün depo sorguları `ProviderId` ile filtrelenir.
- **Kişisel veri:** Uygulama kayıtlarında (log) telefon, e-posta ve doğum tarihi yazılmaz.

## Web paneli (web/app)

Panel saf HTML/CSS/JS ile yazılır. Ortak tema (`:root` renkleri, yazı tipleri, `.button`) `web/shared/` altına alınır. Tanıtım sayfası da aynı tema dosyasını kullanacak şekilde düzenlenir, böylece renkler tek yerde tanımlanır.

- **Giriş ve kayıt:** Basit formlar. Hata mesajları formun altında görünür. Başarılı girişten sonra `/app/` açılır.
- **Panel (`/app/`):**
  - Üstte Ritma adı, sağlayıcının adı ve "Çıkış" bağlantısı.
  - Altında sekmeler: **Bugün**, **Müşteriler**, **Takvim**, **Ayarlar**. Sekmeler adres çubuğundaki `#today`, `#clients`, `#calendar`, `#settings` ile seçilir ve klavyeyle gezilebilir (WAI-ARIA tabs düzeni).
- **Bugün:**
  - O günün randevuları saate göre sıralanır. Her satırda saat aralığı, müşteri adı ve durum etiketi bulunur.
  - Satırdaki işlemler: Geldi ve Gelmedi (yalnızca saati geçmişse), Düzenle, İptal (onay sorulur).
  - "Randevu ekle" düğmesi.
- **Randevu ayrıntısı (her yerden aynı):** Bugün listesindeki bir satır, takvimdeki bir randevu bloğu ya da müşteri ayrıntısındaki bir randevu satırı aynı randevu iletişim kutusunu açar. Bu kutuda durum ve tarih bilgisi ile şu işlemler bulunur: Geldi ve Gelmedi (saati geçmişse), Düzenle (yalnızca Planlandı ise), İptal (yalnızca Planlandı ise, onay sorulur). Böylece başka bir günün randevusu da işaretlenip düzenlenebilir.
- **Randevu ekle ve düzenle (iletişim kutusu):**
  - Müşteri arama kutusu: 2 karakterden sonra arar. Sonuçlardan biri seçilir ya da "Yeni müşteri" ile satır içi form açılır. Formda ad soyad, telefon ve isteğe bağlı doğum tarihi, cinsiyet (Kadın / Erkek / Belirtmek istemiyorum) ve e-posta bulunur.
  - Tarih (`input type=date`), başlangıç ve bitiş saati (`input type=time`, 5 dakikalık adım).
  - Takvimden açıldıysa tarih ve saat dolu gelir.
  - Çakışma uyarısı kutunun içinde gösterilir ve kayıt yapılmaz.
- **Müşteriler:**
  - Arama çubuğu, müşteri listesi (ad, telefon; 2026-12-18 itibarıyla eksik bilgi işareti yok) ve "Müşteri ekle" düğmesi.
  - Bir müşteriye tıklanınca ayrıntı açılır: bilgiler (düzenlenebilir) ile gelecek ve geçmiş randevular.
- **Takvim:**
  - Haftalık ve aylık görünüm arasında geçiş, önceki ve sonraki dönem, "Bugün" düğmesi.
  - **Haftalık:** 7 sütun, 07:00–21:00 arası saat çizgileri, randevular saat bloğu olarak gösterilir. Boş bir alana tıklanınca o gün ve saatle "Randevu ekle" açılır.
  - **Aylık:** Gün ızgarası, her günde randevu sayısı ve ilk birkaç randevunun saati. Bir güne tıklanınca o gün için "Randevu ekle" açılır.
  - Mobilde haftalık görünüm yatay kaydırılabilir olur, sayfanın kendisi yatay taşmaz.
- **Ayarlar:**
  - Haftanın her günü için açık/kapalı seçimi ile başlangıç ve bitiş saati.
  - Seans süresi.
  - Rezervasyon linki ve "Kopyala" düğmesi.

## Rezervasyon sayfaları (web/r)

- **`/r/{slug}`:**
  - Sağlayıcının adı ve seans süresi gösterilir.
  - Sonraki 14 günden bir gün, ardından o günün boş saatlerinden biri seçilir.
  - Ad soyad, telefon ve e-posta girilir, "Randevu al" ile gönderilir.
  - Başarılı olursa onay ekranı ve iptal linki gösterilir. Saat az önce dolduysa uyarı çıkar ve saat listesi yenilenir.
- **`/r/iptal/{token}`:** Randevu bilgisi gösterilir. İptal edilebiliyorsa "Randevuyu iptal et" düğmesi (onay sorulur). Değilse durumu açıklayan bir mesaj.

## Demo verisi

Uygulama `Development` ortamında başlarken bir demo hesabı oluşur:
- E-posta: `demo@ritma.local`, parola: `demo1234`, ad: "Demo Danışman"
- Varsayılan çalışma saatleri.
- 8 örnek müşteri.
- Bugünü ve önümüzdeki iki haftayı kapsayan yaklaşık 15 randevu. Bunların bir kısmı geçmişte, Geldi ya da Gelmedi durumunda; biri de İptal durumunda.

Demo verisi `Production` ortamında oluşturulmaz.

## Test

- **Ritma.Core.Tests:**
  - Telefon normalizasyonu
  - Slug üretimi
  - Çakışma ölçütü (art arda randevular ve iptal edilmiş randevular dahil)
  - Durum geçişleri
  - Boş saat hesabı: çalışma aralığı, seans süresi, 60 dakika kuralı, iptal edilen saatin boşalması
  - Türkçe karakter duyarsız arama
- **Ritma.Api.Tests (`WebApplicationFactory` ile):**
  - Kayıt, giriş, çıkış ve `me`
  - 401 davranışı
  - İki sağlayıcı arasında veri ayrımı (başkasının kaynağına 404)
  - Müşteri ekleme ve aynı telefonda 409
  - Randevu ekleme ve çakışmada 409
  - Düzenleme ve durum geçişleri
  - Linkten randevu alma: mevcut müşteriyle eşleşme ve yeni müşteri oluşturma
  - Aynı saate iki rezervasyon (eşzamanlı): yalnızca biri başarılı olur
  - Danışanın iptali ve ardından saatin yeniden boş görünmesi
  - JSON olmayan gövdenin reddedilmesi
  - İstek sınırlama
- **Web:**
  - Saf JS yardımcıları (takvim ızgarası, tarih biçimleme, telefon biçimleme) için `web/tests/` altında tarayıcıda açılan test sayfaları. Başsız Edge ile çalıştırılır.
  - Panel akışları için ekran görüntüsü ve elle kontrol listesi, uygulama planında yer alır.
- **Taşıma:** Mevcut `signup-form.test.html` taşındıktan sonra da 8/8 geçmeli.

## CLAUDE.md güncellemesi

Bu tur sonunda `CLAUDE.md` yeni yapıya göre güncellenir:
- Depo yapısı (`backend/`, `web/`, ileride `mobile/`).
- Backend için C#/.NET serbesttir. NuGet'ten yalnızca listelenen test paketleri alınır.
- Web için HTML/CSS/JS kuralı sürer. npm yasağı sürer.
- Çalıştırma ve test komutları.
- Git onay kuralı aynen korunur.

## Benim kararlarım (düzeltebilirsin)

- Mobil için token ile giriş bu turda yok. Web çerezle giriş yapar. Mobil eklenirken API'ye token desteği eklenecek; Core ve depolar bundan etkilenmez.
- Telefon yalnızca Türkiye cep numarası.
- Rezervasyon linki 14 gün ilerisini gösterir. Bir saatin gösterilmesi için şu andan en az 60 dakika sonra başlaması gerekir.
- Linkten randevu alırken ve panelden müşteri eklerken yalnızca ad soyad ve telefon zorunludur; e-posta, doğum tarihi ve cinsiyet isteğe bağlıdır (2026-12-18 değişikliği).
- Panelden çalışma saatleri dışına ve geçmişe randevu eklenebilir.
- Çalışma saatleri günde tek aralıktır (öğle arası yok).
- Cinsiyet seçenekleri: Kadın, Erkek, Belirtmek istemiyorum.
- Tanıtım sayfasındaki erken erişim formu bu turda backend'e bağlanmaz, eski davranışı sürer.
- Tanıtım sayfasının `web/` altına taşınması güvenlidir: depoda GitHub Pages kapalı (`has_pages: false`), başka bir yayın yok. Tanıtım sayfası diskten açıldığında da çalışmaya devam eder: ortak temaya göreli `<link>` yoluyla bağlanır, `signup-form.js` klasik script olarak kalır. ES modülleri yalnızca `web/app` ve `web/r` içinde kullanılır.
- Randevu durumu ve iptal işlemleri yalnızca Bugün sekmesinde değil, randevunun göründüğü her yerden (takvim, müşteri ayrıntısı) aynı iletişim kutusuyla yapılır.
- Takvimin haftalık görünümü 07:00–21:00 arasını gösterir; bu aralığın dışındaki randevular günün en üstünde/altında küçük bir işaretle belirtilir.

## Uygulayana kalanlar

- Panelin görsel ayrıntıları (boşluklar, iletişim kutusu tasarımı, takvim blok renkleri). Mevcut koyu tema ve `:root` değişkenleri kullanılacak.
- Bellek içi depoların iç veri yapısı.
- Uç nokta kodlarının dosyalara nasıl bölüneceği. `Features/` altında özellik başına bir dosya önerilir.
- Demo verisindeki isimler ve saatler.
