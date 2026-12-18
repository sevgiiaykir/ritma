# Azure test yayını: oturum devir notu (2026-12-13)

Bu not, Ritma'nın Azure F1 test yayınında kalınan yeri anlatır. Kurulum rehberi: `docs/deployment/azure-free-test.md`. Saatler UTC.

**Güncelleme (2026-12-18):** İki uygulama da çalışıyor. API `404` JSON, frontend `200` döndü; frontend üzerinden `/api` istekleri API'ye ulaşıyor. Azure Monitor'e göre 2026-12-13'ten beri API'de 5xx yok. Kullanıcı kayıt ve randevu akışlarını tarayıcıda denedi, veriler `ritma-azure`'a yazıldı. `QuotaExceeded` durumunun neden oluştuğu ve neyle kalktığı hâlâ doğrulanmadı. Canlı test bulguları ve sonraki değişiklikler (`feature/client-matching`, migration 003) `docs/testing/live-test-plan.md` içinde. Rehber (`azure-free-test.md`) gerçek kuruluma göre güncellendi; bölüm 4'teki yarınki işlerden 1, 5 (kısmen) ve 6 yapıldı.

**Kısa durum (2026-12-13 öğlen güncellemesi, ayrıntı bölüm 3.1):** API'nin açılmama nedeni bulundu ve kullanıcı tarafından düzeltildi. `ConnectionStrings__Ritma` değeri baştan ve sondan çift tırnak içindeydi; API açılışta "bağlantı değeri biçimi geçersiz" hatasıyla kapanıyordu. Tırnaklar kaldırıldı. Ancak `ritma-api` hâlâ `QuotaExceeded` durumunda ve 403 veriyor, kota ekranındaki kullanım 0. **Kota durumunun nedeni hâlâ doğrulanmadı.** Frontend çalışıyor.

---

## 1. Kaynaklar

| Ne | Ad / değer |
|---|---|
| Abonelik | `Azure subscription 1` (kişisel hesap). Azure MCP sorgularında **tenant parametresi verilmeli**, yoksa abonelik listesi boş gelir. Tenant ID: portal → Microsoft Entra ID → Overview. |
| Kaynak grubu | `ritma-test` (Belgium Central) |
| Plan | `ritma-test-plan`: Free F1, Linux |
| API uygulaması | `ritma-api`: https://ritma-api-dud5b9aue3bugfgf.belgiumcentral-01.azurewebsites.net |
| Frontend uygulaması | `ritma-frontend`: https://ritma-frontend-cwexc9c8c3c6agdq.belgiumcentral-01.azurewebsites.net |
| GitHub giriş kimliği | `ritma-github-deploy` (user-assigned managed identity), federated credential `main` branch'i için, yeni (sayısal ID'li) subject biçimi |
| Rol | Website Contributor, yalnızca `ritma-api` ve `ritma-frontend` üzerinde |
| Veritabanı | Neon, `ritma-db` projesi, `ritma-azure` branch'i (schema only). `schema_migrations` içinde `001_initial` ve `002_client_search` var. |
| Workflow'lar | `.github/workflows/deploy-api.yml`, `.github/workflows/deploy-frontend.yml` |
| GitHub Variables | `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` |

Gizli değerler (ör. `ConnectionStrings__Ritma`) yalnızca Azure portalındadır. Bu dosyaya, sohbete ya da MCP çıktısına yazılmaz. Azure MCP'nin `appservice_webapp_settings_get-appsettings` komutu ayar **değerlerini** döndürdüğü için kullanılmaz.

---

## 2. Bugün yapılanlar

1. Uygulamalar ilk denenen bölgelerde açılamadı: West Europe'ta yeni müşteri kabul edilmiyordu, North Europe'ta F1 kotası 0'dı. East US 2 değerlendirildi. Sonunda **Belgium Central**'da açıldı.
2. Azure MCP `dnx` ile kuruldu (Node.js ve Azure CLI yok). Abonelik ancak tenant verilerek görüldü.
3. Neon'da `ritma-azure` branch'i yalnızca şemayla açıldı. Tablolar boş, demo hesabı yok. Şema kontrolleri yapıldı (eklenti, sütunlar, kısıtlar, çakışma kuralı, indeksler); `schema_migrations` kayıtları elle eklendi (rehber 5.1).
4. Deployment Center'da Save'e **basılmadı**, Azure'un main'e commit atması böylece önlendi.
5. `feature/azure-deploy` branch'inde iki workflow yazıldı. Ayrıca **37 API testinin** düşme nedeni bulundu ve düzeltildi: test istemcisi çerez süresini gerçek saate göre değerlendiriyordu (`backend/tests/Ritma.Api.Tests/FakeClockCookieHandler.cs`). Testler: Core 131/131, API 182/182, Frontend 68/68.
6. Action sürümleri GitHub'daki resmi sayfalardan doğrulandı (hepsi Node.js 24 kullanıyor).
7. GitHub'ın 15 Temmuz 2026'dan sonra açılan depolarda sayısal ID'li yeni OIDC subject biçimini kullandığı doğrulandı (depo 2026-11-26'da açılmış). Federated credential bu biçimle kuruldu. Kurulumda branch adı önce yanlış yazılmış (`ritma-main`), sonra `main` olarak düzeltildi.
8. PR #17 merge edildi (`c57dc95`). İki workflow da başarılı. Azure'daki yükleme kayıtları: API 01:59:35–01:59:41, frontend 01:59:41–01:59:49 (OneDeploy).

---

## 3. Açık problem: iki uygulama `QuotaExceeded`, 403

### Doğrulanmış bulgular

| Bulgu | Kaynak |
|---|---|
| İki uygulama 02:05'ten beri `403 - This web app is stopped` dönüyor; 02:12'deki denemede de aynıydı. Portal JSON View'da `state = QuotaExceeded` (kullanıcı). Azure MCP'nin `appservice_webapp_get` komutu ise durumu `Running` gösteriyor; bu yüzden durum için ona güvenilmez. | curl + portal + Azure MCP |
| Yaklaşık 02:00'de API 503 dönüyordu. Frontend sayfaları 200 dönüyor, ama `/api` istekleri 503 alıyordu. | curl |
| Bugünkü toplam CPU süresi: API yaklaşık 13 saniye, frontend yaklaşık 7 saniye. En yüksek bellek: API yaklaşık 60 MiB, frontend yaklaşık 66 MiB. Giden veri: API 0, frontend yaklaşık 34 KB. | Azure Monitor (CpuTime, MemoryWorkingSet, BytesSent) |
| API'nin bellek ölçümü 01:40'tan sonra sıfır, 01:59'daki yüklemeden sonra da yükselmiyor. Yani API yeni sürümle **hiç açılmamış olabilir**. Frontend 02:00–02:10 arasında çalışmış. | Azure Monitor |
| Frontend Quotas ekranı: CPU (Day) 0.01/60 dk, CPU (Short) 0/3 dk, Memory 0/1024 MiB, Data Out 0/165 MiB. Filesystem satırı ekranda yoktu. | Kullanıcı (portal) |
| Etkinlik günlüğünde **"Stop" işlemi yok**. Uygulamaları durduran Azure'un kendisi. Kullanıcının 02:08 (frontend) ve 02:09 (API) "Start" işlemleri başarılı göründü ama 403 sürdü. | Activity Log |
| Ayar değişiklikleri: API'de 23:52 ve 01:49'da app settings, 01:56'da genel ayarlar; frontend'de 01:56'da genel ayarlar. | Activity Log |

### Microsoft belgeleri (learn.microsoft.com, `web-sites-monitor` ve App Service limits)

- F1 sınırları: CPU (Short) 5 dakikada 3 dakika (5 dakikada bir sıfırlanır), CPU (Day) 60 dakika (UTC gece yarısı sıfırlanır), Memory 1024 MB **plan başına**, Bandwidth 165 MB/gün, Storage 1 GB (plandaki tüm uygulamalar toplamı).
- CPU (Short), CPU (Day) ya da Bandwidth aşılırsa uygulama kota sıfırlanana kadar durur ve her istek 403 alır. Memory aşılırsa uygulama "geçici olarak" durur; bunun ne zaman sıfırlandığı yazmıyor. Filesystem aşılırsa uygulama durmaz, yazma işlemleri hata verir.
- Elle "Start" yapmanın kota durdurmasını kaldırıp kaldırmadığı belgede yazmıyor.
- Kudu (SCM) istekleri metriklere dahil. Yükleme işleminin CPU kotasına sayılıp sayılmadığı belgede yazmıyor.

### Olası nedenler (hiçbiri doğrulanmadı)

1. **Plan düzeyinde bellek sınırı.** Memory sınırı uygulama başına değil plan başına. İki .NET uygulaması ve yükleme işlemleri (Kudu) aynı anda belleği aşmış olabilir. Ekranda görünen değer anlık olduğu için şu an 0 gösteriyor olabilir.
2. **Yükleme sırasında CPU (Short) aşıldı.** İki yükleme 8 saniye arayla yapıldı. Yükleme işleminin CPU'su uygulamanın CpuTime metriğinde görünmüyor olabilir.
3. **API açılırken çöküp sürekli yeniden başladı.** API'nin 503 vermesi ve bellek ölçümünün sıfır olması bunu destekliyor. Açılış hatasının bilinen nedenleri: `Frontend__BaseUrl` biçimi ya da veritabanı bağlantı değeri.
4. **Kota durumu sıfırlanmadı.** Kullanım sıfırlandığı halde `QuotaExceeded` durumu temizlenmemiş olabilir.

### 3.1 2026-12-13 sabah ve öğlen bulguları

**Doğrulandı:**

| Bulgu | Kaynak |
|---|---|
| **API açılış hatası:** `Veritabanı bağlantı değeri biçimi geçersiz (Host=…;Database=… biçimi beklenir)`. | Portal → Support + Troubleshooting → Web App Troubleshooter (kullanıcı) |
| **Neden:** Azure'daki `ConnectionStrings__Ritma` değeri baştan ve sondan çift tırnak içindeydi. Kullanıcı tırnakları kaldırıp kaydetti. | Kullanıcı (portal) |
| Hata kodda nereden geliyor: değer `NpgsqlDataSource.Create` ile ilk kullanımda ayrıştırılıyor (`backend/src/Ritma.Infrastructure/ServiceCollectionExtensions.cs`). Ayrıştırmada oluşan her `ArgumentException` bu tek mesaja çevriliyor (`DatabaseErrors.cs`). API sonra `DatabaseStartupException` ile kapanıyor (`DatabaseStartup.cs`). Kodda bundan başka bir biçim kontrolü yok. | Kod |
| Aynı API paketi yerelde Production ortamında, aynı `Frontend__BaseUrl` ile ve veritabanı olmadan açılıyor ve 404 JSON dönüyor. | Yerel deneme |
| Frontend çalışıyor: ana sayfa 200 dönüyor (ilk istek ~41 saniye, uykudan uyanma). Portal "Quota exceeded" gösterse de frontend istek alıyor, CPU ve bellek kullanıyor. | curl + Azure Monitor |
| API yüklemeden (01:59) beri hiç çalışmadı: 02:30–10:30 arası CPU, bellek ve istek sayısı 0. 11:01'deki istek 71 saniye bekleyip 503 döndü. | Azure Monitor + curl |
| Kayıt ekranındaki "Sunucu zamanında yanıt vermedi" mesajı, frontend proxy'sinin 504'üdür: API 30 saniyede yanıt vermedi. | Proxy kuralı |
| Neon `ritma-azure` branch'inde `providers` tablosu boş. API hiç bağlanamadığı için beklenen durum. | Kullanıcı |

**Npgsql 11.0.0 ile sahte değerler üzerinde yapılan deneme (gerçek değer okunmadı):**

| Değer biçimi | Sonuç |
|---|---|
| `Host=…;Database=…;Username=…;Password=…;SSL Mode=Require` | geçerli |
| Tamamı çift ya da tek tırnak içinde | **hata** |
| `postgresql://…` adres biçimi | **hata** |
| `channel_binding=require` (adres biçimindeki alt çizgili ad) | **hata** |
| `Channel Binding=Require` | geçerli |
| `sslmode` küçük harf, `Server=` / `User Id=` adları, sonda `;` ya da boşluk/satır sonu | geçerli |
| Parolada tırnaksız `;` | **hata** |
| Parolada `;` var ama parola `'…'` içinde | geçerli |

Tırnaklar kaldırıldıktan sonra değer hâlâ biçim hatası veriyorsa olası nedenler bunlar: adres biçiminden kalan `channel_binding`, `postgresql://` biçimi ya da parolada tırnaksız `;`. Biçim doğru olsa bile bağlantı başka nedenlerle başarısız olabilir (yanlış parola, yanlış branch adresi); o zaman log mesajı farklı olur (`kullanıcı adı ya da parola yanlış`, `sunucuya ulaşılamadı`).

**Olası, doğrulanmadı:**
- API açılışta kapanınca Azure onu sürekli yeniden başlatmaya çalışmış olabilir. Bu döngü F1'de kota durumunu tetiklemiş olabilir; ama Azure Monitor'de CPU kullanımı görünmüyor.
- CPU (Day) kotası UTC gece yarısında sıfırlanır (Türkiye saatiyle 03:00). Durum 2026-12-13 02:05 UTC'de başladıysa ilk olası sıfırlanma 2026-12-14 00:00 UTC'dir.
- Kullanıcı 02:09'da yalnızca "Start" yaptı; "Stop" + "Start" ya da "Restart" denenmedi.

---

## 4. Yarın yapılacaklar (öncelik sırasıyla)

Her adımda: Azure'da değişiklik, Start/Restart, yükleme, commit/push ve veritabanı işlemi yalnızca kullanıcının o adım için açık onayıyla yapılır.

1. **Durumu yeniden oku (salt okunur, tek seferlik).**
   - Kullanıcı portalda iki uygulamanın JSON View'ındaki `state` ve `usageState` değerlerine bakar.
   - Claude adresleri birer kez dener: API için `curl -s -o /dev/null -w "%{http_code}" <API>/api/public/providers/yok` (beklenen: 404 JSON), frontend için `<Frontend>/` (beklenen: 200).
   - UTC gece yarısından sonra kota sıfırlanmış olabilir.
2. **Hangi kotanın aştığını bul (kullanıcı, portal).**
   - İki uygulama için **Diagnose and solve problems** → "Web App Down" ve "Application Logs". Azure MCP'de bu araçlar boş tablo döndürüyor.
   - **App Service plan** `ritma-test-plan` → Quotas: Memory ve Filesystem satırları da görünüyor mu?
3. **API açılış logunu al (kullanıcı, portal).**
   - `ritma-api` → **App Service logs** → Application logging: File System → Save.
   - **Log stream**'de açılış satırları, özellikle `Ritma.Database` ve `BaseUrl` geçenler. Paylaşmadan önce bağlantı değeri içeren kısımlar silinir.
4. **Nedene göre ücretsiz çözüm (her biri ayrı onayla).**
   - Ayar hatasıysa: portalda ayarı düzelt (rehber bölüm 6).
   - Kota yükleme anında aşılıyorsa: iki workflow'u aynı anda değil sırayla çalıştırmak (ortak `concurrency` grubu ya da tek workflow). Bu bir kod değişikliğidir: branch, PR ve onay gerekir.
   - Bellek plan sınırındaysa: iki uygulamayı ayrı ücretsiz planlara taşımak düşünülebilir (Free plan sınırı bölge başına 10 plan). Bu yeni kaynak oluşturur, onay gerekir; ücretsiz kalıp kalmadığı doğrulanmalı.
5. **Uygulamalar açılınca canlı test listesi (henüz hiçbiri yapılmadı).**
   - API'den 404 JSON yanıtı geliyor mu.
   - Kayıt, giriş, Bugün/Müşteriler/Takvim/Ayarlar sekmeleri.
   - Müşteri ekleme, randevu oluşturma.
   - Rezervasyon linkiyle randevu alma ve iptal linkiyle iptal etme. Link frontend adresiyle başlamalı.
   - Rehber bölüm 8'deki kontroller.
6. **Rehberi gerçek sürece göre güncelle.** Kullanıcı bu güncellemeyi istedi ama neden belli olana kadar bekletildi. Eklenecekler:
   - Denenen bölgeler ve alınan hatalar.
   - Neon "schema only" branch'i ve elle eklenen `schema_migrations` kayıtları.
   - OIDC'nin yeni subject biçimi (Organization ID ve Repository ID; ID'ler GitHub API'den alınıyor).
   - MCP'nin gerçekte yapabildikleri ve yapamadıkları (aşağıdaki tablo).
   - Bu kota sorunu ve çözümü.
   - "Actions'ın yeşil olması, uygulamanın çalıştığı anlamına gelmez" notu.

---

## 5. Azure MCP (`azure-dnx`) bu oturumda neyi yapabildi

| Çalıştı | Çalışmadı |
|---|---|
| `subscription_list` (tenant verilince) | `arm` → `get_resource`, `execute_query` (genel "unexpected error") |
| `group_resource_list` | `resourcehealth` (abonelikte `Microsoft.ResourceHealth` sağlayıcısı kayıtlı değil, 409) |
| `appservice_webapp_get` (ama durumu `QuotaExceeded` yerine `Running` gösterdi) | `appservice_webapp_diagnostic_diagnose` (boş tablo döndü) |
| `appservice_webapp_deployment_get` | Federated credential ve site ayarlarını okuma (`arm` aracıyla) |
| `role_assignment_list` | |
| `monitor_metrics_batchquery`, `monitor_activitylog_list` | |

---

## 6. İlgili dosyalar

- `docs/deployment/azure-free-test.md`: kurulum rehberi (merge edilmiş sürüm; gerçek süreçle güncellenmesi bekliyor)
- `.github/workflows/deploy-api.yml`, `.github/workflows/deploy-frontend.yml`
- `backend/src/Ritma.Api/Program.cs`: açılış sırası (ayar kontrolü, veritabanı, şema betikleri)
- `backend/src/Ritma.Infrastructure/Postgres/SchemaMigrator.cs`: `schema_migrations` mantığı
- `backend/tests/Ritma.Api.Tests/FakeClockCookieHandler.cs`: test saati düzeltmesi

Yerel depo durumu (2026-12-13 öğlen): yerel `main`, `origin/main` ile aynı (`c57dc95`). Bu dosya ve `CLAUDE.md`'deki eklemeler commit edilmedi.

---

## 7. Microsoft desteği için teknik özet (İngilizce, gönderilmeye hazır)

Destek talebinde konu olarak **Service and subscription limits (quotas)** ya da **Web App (Linux) → Availability** seçilebilir. Abonelik ID'si formda ayrıca istenir. Bu özete gizli değer konmaz.

> **Subject:** Linux Free (F1) web app stuck in QuotaExceeded (HTTP 403) although quota usage is ~0
>
> **Resources:** Resource group `ritma-test`, region Belgium Central, App Service plan `ritma-test-plan` (Free F1, Linux). Apps: `ritma-api` and `ritma-frontend` (.NET 10, code deployment via GitHub Actions / OneDeploy).
>
> **Timeline (UTC, 2026-12-13):**
> - 01:59 — both apps deployed successfully (OneDeploy).
> - ~02:00 — `ritma-api` returned 503; `ritma-frontend` served 200.
> - ~02:05 — both apps started returning "Error 403 – This web app is stopped." Portal state: QuotaExceeded. No Stop operation appears in the Activity Log.
> - 02:08 / 02:09 — manual Start on both apps succeeded in the Activity Log, but 403 continued.
> - Later the root cause of the API startup failure was found and fixed: the `ConnectionStrings__Ritma` app setting was wrapped in double quotes, so the app exited at startup with a connection-string format error. The quotes were removed.
>
> **Current state:** `ritma-api` still shows QuotaExceeded and returns 403. Runtime status: "Issues Detected". `ritma-frontend` also shows QuotaExceeded in the portal but serves requests normally.
>
> **Quota usage shown in the portal:** CPU (Day) 0.01/60 min, CPU (Short) 0/3 min, Memory 0/1024 MiB, Data Out 0/165 MiB. Azure Monitor shows `ritma-api` CpuTime, MemoryWorkingSet and Requests at 0 from 02:30 to 10:30 UTC.
>
> **Questions:**
> 1. Which quota put the apps into QuotaExceeded, given the near-zero usage shown?
> 2. Can repeated container restarts after a startup failure count toward F1 quotas?
> 3. How can the QuotaExceeded state be cleared on the Free tier without upgrading the plan?
