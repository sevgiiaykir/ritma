# Ritma'yı Azure'da ücretsiz test yayınına alma

Bu rehber Ritma'yı **geçici bir test için** Azure App Service'in ücretsiz (F1) planında yayına almayı adım adım anlatır. Gerçek canlı kullanım için hazırlanmadı; bu durumun sınırları [Bilinen sınırlar](#10-bilinen-sınırlar) bölümündedir.

Bilgiler 2026-12-09 tarihinde Microsoft ve Neon belgelerinden kontrol edildi. Belgelerde bulunamayan ya da yalnızca kullanıcı forumlarında geçen konular **"doğrulanmadı"** diye işaretlidir. Portaldaki menü adları zamanla değişebilir. Azure MCP kurulumu (bölüm 3) 2026-12-12'de Node.js olmadan, `dnx` ile çalışacak şekilde yeniden yazıldı. 2026-12-18'de rehber gerçekte yapılan kuruluma göre güncellendi; gerçek kaynaklar ve karşılaşılan sorunlar [Gerçek kurulum](#gerçek-kurulum-2026-12-13) bölümünde.

**Canlı testler** bu rehberde değil, ayrı bir notta: `docs/testing/live-test-plan.md`.

**Sırayla yapılacaklar:**

1. Ön koşulları kontrol et (bölüm 1).
2. Azure hesabını aç (bölüm 2). ✔ Yapıldı.
3. Azure MCP'yi `dnx` ile kur ve aboneliğini listeleyerek bağlantıyı doğrula (bölüm 3).
4. Portalda iki ücretsiz (F1) web uygulamasını oluştur (bölüm 4).
5. Neon'da yayına özel `ritma-azure` branch'ini aç (bölüm 5). ✔ Yapıldı. API'yi açmadan önce şema kayıtlarını kontrol et (5.1).
6. Uygulama ayarlarını gir (bölüm 6).
7. GitHub Actions için Azure kimliğini ve GitHub değişkenlerini hazırla (bölüm 7). Workflow'lar PR ile `main`'e girince yayın kendiliğinden başlar.
8. Çalıştığını kontrol et (bölüm 8). Sorun çıkarsa bölüm 9'a bak.

Kurulacak yapı:

```
Tarayıcı ──HTTPS──> ritma-frontend (App Service)  ──HTTPS /api──> ritma-api (App Service) ──> Neon PostgreSQL
                    sayfalar + /api proxy'si                       yalnızca /api
```

İki uygulama aynı ücretsiz plan içinde çalışır. Adresleri Azure verir, ör. `ritma-frontend-abc123.germanywestcentral-01.azurewebsites.net`.

---

## Gerçek kurulum (2026-12-13)

| Ne | Değer |
|---|---|
| Abonelik | `Azure subscription 1` (kişisel hesap). Azure MCP sorgularında `tenant` verilmeli, yoksa abonelik listesi boş gelir. |
| Kaynak grubu ve bölge | `ritma-test`, **Belgium Central** |
| Plan | `ritma-test-plan`, Free F1, Linux |
| Uygulamalar | `ritma-api`, `ritma-frontend` (adresler devir notunda: `docs/deployment/azure-session-handoff.md`) |
| Giriş kimliği | `ritma-github-deploy` (user-assigned managed identity); rol: yalnızca iki uygulamada **Website Contributor** |
| Veritabanı | Neon, `ritma-azure` branch'i (schema only) |
| Yayın | `.github/workflows/deploy-api.yml`, `deploy-frontend.yml` (PR #17 ile `main`'e girdi) |

**Karşılaşılan sorunlar ve çözümleri:**

| Sorun | Neden / çözüm |
|---|---|
| West Europe'ta uygulama açılamadı | Bölge yeni müşteri kabul etmiyordu. |
| North Europe'ta F1 seçilemedi | Bu abonelikte F1 kotası 0'dı. East US 2 değerlendirildi, sonunda **Belgium Central** kullanıldı. |
| OIDC girişi | Depo 2026-11-26'da açıldığı için GitHub sayısal ID'li yeni subject biçimini kullanıyor (Organization ID ve Repository ID; ID'ler GitHub API'den alınır). Federated credential bu biçimle kuruldu. Branch adı ilk denemede yanlış yazıldı (`ritma-main`), `main` olarak düzeltildi (bkz. 7.2). |
| İlk yayından sonra iki uygulama 403 `QuotaExceeded` | Görünen kota kullanımı neredeyse 0'dı; **kesin neden doğrulanmadı**. API'nin açılamaması (aşağıdaki satır) ve yeniden başlama denemeleri olası bir etken. 2026-12-18'de iki uygulama da çalışıyordu. |
| API açılmıyordu: "bağlantı değeri biçimi geçersiz" | `ConnectionStrings__Ritma` değeri portalda **çift tırnak içinde** girilmişti. Tırnaklar kaldırılınca API açıldı (bkz. 6.2). |
| Actions yeşil, uygulama kapalı | Yeşil iş yalnızca yüklemenin bittiğini gösterir; uygulamanın açıldığını göstermez. Adres ayrıca denenir (bölüm 8). |

---

## Önce bilinmesi gerekenler

**1. Azure MCP her işi yapamıyor.** Microsoft'un araç listesine göre Azure MCP Server'ın App Service araçları şunlar:

| Yapabilir | Yapamaz |
|---|---|
| Web uygulamalarını listeleme ve ayrıntılarını gösterme | Web uygulaması ya da App Service planı oluşturma |
| Uygulama ayarlarını okuma ve ekleme, değiştirme, silme | Kodu (zip) yükleme |
| Uygulamayı başlatma, durdurma, yeniden başlatma | Canlı log akışını gösterme |
| Tanılama (diagnostics) sonuçlarını ve yükleme kayıtlarını gösterme | |

Bu yüzden rehberde işler şöyle bölünür:
- **Portalda sen yaparsın:** uygulamaları ve GitHub Actions'ın giriş kimliğini oluşturmak, log akışını açmak, veritabanı bağlantı değerini girmek.
- **Kodu GitHub Actions yükler** (bölüm 7).
- **MCP ile Claude yapabilir:** gizli olmayan ayarları girmek, yeniden başlatmak, durumu kontrol etmek, sorun tanılamak.

Veritabanı bağlantı değeri parola içerir. Claude'a MCP ile girdirilirse sohbete düşer, bu yüzden onu portalda sen girersin.

**2. Ücretsiz deneme (Free Trial) aboneliği App Service oluşturmayı engelleyebilir.** Bu Microsoft'un resmi belgelerinde yazmıyor, ama 2025–2026 tarihli birçok kullanıcı forumu kaydında aynı sorun anlatılıyor. Ücretsiz deneme aboneliğinde Free (F1) dahil App Service planı oluşturulurken `SubscriptionIsOverQuotaForSku` ya da "Current Limit … 0" hatası çıkıyor. Bildirilen çözüm aboneliği **Kullandıkça Öde** (Pay-As-You-Go) aboneliğine yükseltmek. F1 planı orada da ücretsiz. Ayrıntılar [Adım 4.3](#43-kota-hatası-alırsan)'te.

---

## 1. Ön koşullar

- [ ] Bilgisayarda .NET 10 SDK kurulu (`dotnet --list-sdks` → `10.0.x`). Bu rehber yazılırken `10.0.401` kurulu.
- [ ] Neon hesabın var (geliştirme veritabanı zaten orada).
- [ ] Banka ya da kredi kartı (ön ödemeli kart kabul edilmiyor) ve cep telefonu numarası.
- [ ] Azure CLI ve Node.js **gerekmiyor**. Azure MCP .NET 10'un `dnx` komutuyla çalıştırılır (bölüm 3), yönetici yetkisi gerekmez.
- [ ] Claude Code'da Azure eklentisi kurulu (`azure@claude-plugins-official`). Bu bilgisayarda kurulu.

---

## 2. Azure hesabı açma

1. https://azure.microsoft.com/free adresine git ve **Start free** / **Ücretsiz başlayın** düğmesine tıkla.
2. Microsoft hesabınla ya da GitHub hesabınla giriş yap.
3. Kimlik doğrulaması için telefon numaranı ve kartını gir. Microsoft bunları hesabın gerçek bir kişiye ait olduğunu doğrulamak için istiyor.
   - Kayıtta ücret alınmaz. Kartında 1 dolar (ya da karşılığı) geçici bir provizyon görebilirsin; doğrulamadan sonra kalkar.
   - Her kişi bu ücretsiz hesaptan yalnızca bir tane açabilir.
4. Kayıt bitince Azure Portal'a (https://portal.azure.com) gir.

**Hesapta neler var:**
- 30 gün boyunca kullanılabilecek 200 dolar kredi. F1 ücretsiz olduğu için bu krediye dokunulmaz.
- 30 gün dolunca ya da kredi bitince hesabı Kullandıkça Öde aboneliğine geçirmen gerekir. Geçirmezsen hesap ve içindeki uygulamalar kapanır.
- 12 ay ücretsiz servislerin süresi bitince bu servisler ücretli hâle gelir. Bu rehber bunlardan hiçbirini kullanmaz; yalnızca F1 kullanılır.

---

## 3. Azure MCP kurulumu (dnx ile, Node.js olmadan)

Bu bölüm 2026-12-12'de güncellendi.

### 3.1 Neden eklenti tek başına yetmiyor

Claude Code'un Azure eklentisi (`/plugin install azure@claude-plugins-official`) MCP sunucusunu Node.js'in `npx` komutuyla başlatıyor. Node.js'i kurmak bu şirket bilgisayarında yönetici yetkisi istiyor. Node.js olmadığı için eklentinin sunucusu bağlanamıyor: `claude mcp list` çıktısında `plugin:azure:azure … ✘ Failed to connect` görünür.

Çözüm: Microsoft aynı sunucuyu NuGet'te `Azure.Mcp` paketi olarak da yayınlıyor ve README'de .NET 10 SDK'nın `dnx` komutuyla çalıştırmayı anlatıyor. `dnx` paketi kalıcı olarak kurmadan çalıştırır, paketi NuGet önbelleğine indirir (Microsoft'un `dotnet tool exec` belgesi). Yönetici yetkisi gerekip gerekmediği belgede yazmıyor; Adım 1'de görülür.

**Bu bölümdeki bilgilerin kaynağı** (2026-12-12'de kontrol edildi):
- Microsoft: Azure MCP README'si, komut listesi (`azmcp-commands.md`), Authentication.md, `dotnet tool exec` belgesi, Azure kimlik zinciri belgesi. Claude Code: MCP belgesi.
- Bu bilgisayarda denendi: eklentinin ayarı (`npx` kullanıyor), `dotnet dnx`'in `--yes` seçeneğini tanıması, PowerShell'in `--` işaretlerini programa olduğu gibi aktarması.
- Belgede olmayıp çıkarım olan yerler **"(doğrulanmadı)"** diye işaretli.

Eklentiyi silmiyoruz. Eklentinin Azure becerileri işe yarıyor, yalnızca bozuk sunucusunu kapatıyoruz. Yerine `azure-dnx` adıyla ayrı bir sunucu ekliyoruz. Bu kayıt yalnızca senin bilgisayarında ve yalnızca bu proje için tutulur (`~/.claude.json`), depoya bir dosya eklenmez.

**Şirket kısıtlamaları:** Aşağıdaki adımlardan biri şirketin bir engeline takılırsa (nuget.org'a erişim engeli, tarayıcı girişinin engellenmesi, cihaz politikası uyarısı gibi), o adımda dur. Engeli aşmaya çalışma, gerekirse BT ekibine sor.

### 3.2 Adım adım kurulum

**Adım 1: Paketin inebildiğini dene (Azure'a bağlanmaz).**
Bir PowerShell penceresi aç ve şunu çalıştır:

```powershell
dotnet dnx Azure.Mcp --source https://api.nuget.org/v3/index.json --yes -- azmcp -h
```

- `--source`: paketi yalnızca resmi nuget.org'dan al. `--yes`: "indirip çalıştırayım mı?" sorusunu kendiliğinden onayla. İkisi de README'deki resmi komutta var.
- `azmcp -h`: Microsoft'un komut listesindeki "kullanılabilir komutları göster" komutu. Azure'a bağlanmaz.
- İlk çalıştırmada paket iner, bu biraz sürebilir. Sonunda komut grupları listelenmeli; listelenirse bu adım tamam.
- **README iki farklı yazım gösteriyor:** dnx örneğinde `-- azmcp server start`, Copilot örneğinde `azmcp` olmadan `server start`. Yukarıdaki komut hata verirse `azmcp` kelimesini çıkarıp dene: `dotnet dnx Azure.Mcp --source https://api.nuget.org/v3/index.json --yes -- -h`. Hangisi çalışırsa Adım 2'de de o yazımı kullan.
- nuget.org'a erişilemiyor hatası alırsan şirket ağı engelliyor olabilir. Burada dur.

**Adım 2: Claude Code'a `azure-dnx` sunucusunu ekle.**
PowerShell'de depo klasörüne geç ve komutu **tek satır** olarak çalıştır:

```powershell
cd $HOME\source\repos\CodeWithClaude\Ritma
claude mcp add --env AZURE_TOKEN_CREDENTIALS=InteractiveBrowserCredential --transport stdio azure-dnx -- dotnet dnx Azure.Mcp --source https://api.nuget.org/v3/index.json --yes -- azmcp server start --read-only
```

Komutun parçaları:
- Seçeneklerin sırası önemli: önce `--env …`, sonra `--transport stdio`, sonra sunucu adı. Claude Code belgesine göre `--env`'den hemen sonra sunucu adı gelirse ad da bir ortam değişkeni sanılır. Bu durumda komut `Invalid environment variable format: azure-dnx` hatasıyla durur (2026-12-13'te bu hatayla karşılaşıldı). İlk `--` işaretinden sonrası olduğu gibi sunucuya gider.
- `azure-dnx`: sunucunun adı. Eklentininkinden (`azure`) farklı olduğu için çakışmaz.
- Kapsam yazılmadığı için kayıt **local** olur (belge): yalnızca bu proje, yalnızca senin bilgisayarın (`~/.claude.json`).
- `dotnet dnx`: README'nin dnx örneğinde `dnx` yazıyor. Microsoft'un belgesine göre `dnx`, `dotnet dnx`'i çağıran bir betik. README'nin Copilot bölümü de `dotnet dnx` biçimini kullanıyor. Burada doğrudan `dotnet dnx` kullanılıyor, çünkü bu bilgisayarda `dnx` bir `.cmd` dosyası. Claude Code'un `.cmd` dosyasını başlatırken sorun çıkarıp çıkarmayacağı doğrulanmadı, bu yüzden önlem olarak bu biçim seçildi.
- `--read-only`: Microsoft'un komut listesindeki seçenek: "Only expose read-only operations". Sunucu yalnızca okuma yapan araçları açar, Azure'da hiçbir şeyi değiştiremez. Bölüm 6'da ayarları Claude'a girdirmek istersen bu kayıt `--read-only` olmadan yeniden eklenir; ayarları portalda kendin girersen hiç kaldırmana gerek yok.
- `AZURE_TOKEN_CREDENTIALS=InteractiveBrowserCredential`: yalnızca **tarayıcıdan giriş** kullanılsın demek. Azure MCP'nin Authentication.md belgesi bu değişkenle tek bir giriş yolu seçilebildiğini söylüyor. Azure kimlik zinciri belgesi de `InteractiveBrowserCredential`'ı geçerli değerler arasında sayıyor. Ama Azure MCP'nin bu değeri kabul ettiği kendi belgesinde açıkça yazmıyor (doğrulanmadı). Bu ayar olmazsa MCP tarayıcıdan önce Visual Studio'nun oturumunu dener. Visual Studio'da şirket hesabınla oturum açıksan Hotmail hesabın yerine şirket hesabı kullanılabilir.

Kontrol: aynı pencerede `claude mcp list` çalıştır. Belgeye göre her sunucunun yanında durum yazar: `✔ Connected`, `! Needs authentication` ya da `✘ Failed to connect`. `azure-dnx` satırında `✘` görünürse 3.3'e bak. 2026-12-13'te bu bilgisayarda `✔ Connected` göründü (paket sürümü 3.0.3). Bu aşamada Azure'a giriş istenmedi.

**Adım 3: Eklentinin bozuk sunucusunu kapat.**
Claude Code'da `/mcp` yaz → `plugin:azure:azure`'u seç → menüden **Disable**. Belgeye göre bu seçim yalnızca bu proje için kaydedilir ve sunucu `⊘ Disabled for this project (re-enable via /mcp)` olarak görünür. Eklenti kurulu kalır; sunucuyu yine `/mcp` ekranından tekrar açabilirsin.

**Adım 4: Claude Code oturumunu yeniden başlat.**
Claude Code'dan çık (`/exit`) ve depo klasöründe `claude` ile yeniden aç. Yeni MCP araçları ancak yeni oturumda yüklenir.

**Adım 5: Giriş yap ve bağlantıyı doğrula.**
Yeni oturumda Claude'a şunu yaz: **"Azure aboneliklerimi listele, başka hiçbir şey yapma."**
1. Tarayıcıda Microsoft giriş sayfası açılır.
2. **Hotmail hesabını** seç, şirket hesabını değil.
3. Claude'un cevabında **Azure subscription 1** görünürse kurulum tamam. Bundan sonra rehberin 4. bölümüne (web uygulamalarını oluşturma) geçebilirsin.

### 3.3 Sorun çıkarsa

| Belirti | Ne yapmalı |
|---|---|
| `claude mcp list`'te `azure-dnx … ✘ Failed to connect` | Adım 1'deki komutu tekrar çalıştır, hata mesajını Claude'a göster. Yardım metni çıkıyorsa sorun büyük olasılıkla Adım 2'deki komutun yazımındadır. |
| İlk açılışta bağlantı zaman aşımına uğruyor | Paket henüz inmemiş olabilir (doğrulanmadı). Adım 1'i bir kez çalıştırıp paketin inmesini bekle, sonra `/mcp` ekranında `azure-dnx` → **Reconnect**. |
| Tarayıcı açılmıyor ya da `AZURE_TOKEN_CREDENTIALS` hatası geliyor | Değer kabul edilmemiş olabilir. Hatayı Claude'a göster. Kaydı silip (3.4) `--env …` kısmı olmadan yeniden eklemek bir seçenek, ama o zaman Visual Studio'nun oturumu kullanılabilir: Adım 5'te listelenen aboneliğin **senin** aboneliğin (Azure subscription 1) olduğunu mutlaka kontrol et. Şirket aboneliği görünürse dur. |
| Giriş sayfasında şirket politikası ya da cihaz uyarısı | Dur, aşmaya çalışma. |

### 3.4 Geri alma

- Kaydı silmek: depo klasöründe `claude mcp remove azure-dnx --scope local` (belgedeki biçim: `claude mcp remove <ad> --scope <kapsam>`).
- Eklentinin sunucusunu tekrar açmak: Claude Code'da `/mcp` → `plugin:azure:azure` → tekrar aç.
- İnen paket NuGet önbelleğinde kalır.

### 3.5 Güvenlik

- MCP giriş yaptığın hesabın Azure yetkileriyle çalışır. Salt okunur mod **var**: `azmcp server start --read-only` (Adım 2'deki kayıt bu modla eklenir). Bu rehberin önceki sürümünde "salt okunur mod yok" yazıyordu, bu yanlıştı.
- Claude değişiklik yapan araçları (ayar değiştirme, yeniden başlatma) kullanmadan önce ne yapacağını söyleyip onay alır.
- Bağlantı değeri gibi gizli değerleri MCP'ye verme. Bunları portalda sen gir.

---

## 4. Web uygulamalarını oluşturma (portal)

### 4.1 API uygulaması

1. Portalda üstteki arama kutusuna `App Services` yaz ve **App Services**'i aç.
2. **Create** → **Web App**.
3. **Basics** sekmesini şöyle doldur:

| Alan | Değer |
|---|---|
| Subscription | Aboneliğin |
| Resource group | **Create new** → `ritma-test` |
| Name | `ritma-api` (dolu çıkarsa sonuna bir ek koy) |
| Publish | **Code** |
| Runtime stack | **.NET 10 (LTS)** |
| Operating System | **Linux** |
| Region | Neon veritabanına yakın bir bölge (aşağıya bak) |
| Linux Plan | **Create new** → `ritma-test-plan` |
| Pricing plan | **Free F1** |

   - **Bölge:** Neon veritabanın Frankfurt'taysa (bağlantı adresinde `eu-central-1` geçer) yakın bir Avrupa bölgesi seç. Gerçek kurulumda West Europe yeni müşteri kabul etmedi, North Europe'ta F1 kotası 0'dı; **Belgium Central** çalıştı.
   - **Runtime stack:** Listede .NET 10 yoksa dur ve Claude'a söyle. Microsoft'un portal adımlarında ".NET 8" yazıyor, ama aynı sayfanın geri kalanı .NET 10'dan söz ediyor; bu belgede bir hata gibi görünüyor. Ritma .NET 10 ile derleniyor.
   - **Neden Linux:** Rehberin ilk sürümündeki portal yükleme yöntemi yalnızca Linux'ta vardı; uygulamalar Linux olarak oluşturuldu ve ayar adları (bölüm 6) buna göre yazıldı.
4. Diğer sekmeleri olduğu gibi bırak. **Review + create** → **Create**.
5. Kurulum bitince **Go to resource**'a tıkla. **Overview** sayfasındaki **Default domain** değerini not et: `ritma-api-<ek>.<bölge>.azurewebsites.net`.
   - Azure yeni uygulamalara bu biçimde, tahmin edilemeyen bir ek içeren bir adres veriyor. Adresi uygulama adından tahmin etme; buradan kopyala.

### 4.2 Frontend uygulaması

Aynı adımları şu farklarla tekrarla:
- **Name:** `ritma-frontend`
- **Resource group:** `ritma-test` (yeni oluşturma, var olanı seç)
- **Linux Plan:** `ritma-test-plan` (yeni oluşturma, var olanı seç; iki uygulama aynı ücretsiz planda çalışır)

**Default domain** değerini bunun için de not et.

### 4.3 Kota hatası alırsan

`SubscriptionIsOverQuotaForSku`, "Current Limit (…): 0" ya da "quota of 0 instances" gibi bir hata alırsan:

1. Portalda **Subscriptions**'ı aç ve aboneliğinin türüne bak.
2. Abonelik "Free Trial" ise **Upgrade** ile Kullandıkça Öde aboneliğine geç. F1 planı orada da ücretsizdir; ücretli bir kaynak açmadıkça fatura çıkmaz. Kalan kredin 30 günün sonuna kadar kullanılabilir.
3. Yükseltmeden sonra web uygulamasını yeniden oluşturmayı dene.
4. Hata sürerse portalda **Help + support** → **Create a support request**'i aç. Konu olarak **Service and subscription limits (quotas)**, ardından **Web App** seç ve kullandığın bölge için kota iste.
   - Yükseltmeden sonra da kotanın 0 kaldığına dair kullanıcı kayıtları var (doğrulanmadı).

---

## 5. Yayın veritabanı (Neon)

Yayın, geliştirme veritabanını **kullanmaz**. Yeni veritabanı açmak yerine Neon projesinde geliştirme branch'inden **yalnızca şemayla** ayrı bir branch açılır. ✔ Yapıldı: branch adı `ritma-azure`.

**Branch ne demek:** Neon branch'inin kendi sunucu adresi (endpoint) vardır. Yayında yapılan değişiklikler geliştirme branch'ine geçmez, geliştirmedekiler de buraya geçmez. Veritabanı adı geliştirmedekiyle aynı kalır.

1. https://console.neon.tech adresinde Ritma projesini aç.
2. ✔ **Branches** → **Create branch**. Ad: `ritma-azure`, kaynak: geliştirmede kullandığın branch, seçenek: **Branch schema only**. Tablolar gelir, kayıtlar gelmez. 2026-12-13'te kontrol edildi: `providers`, `clients`, `appointments` boş, demo hesabı yok.
3. **Connect** düğmesine tıkla. **Branch** olarak `ritma-azure`'u, **Database** olarak geliştirmede kullandığın veritabanını seç (test veritabanını değil). Bağlantı adresini kopyala.
   - Adresteki sunucu adının geliştirme adresinden farklı olduğunu kontrol et. Aynıysa yanlış branch seçilmiştir.
4. Adresi Npgsql biçimine çevir (gizli değer dosyasının şablonundaki `backend/.env.example` biçimiyle aynı):
   ```
   postgresql://KULLANICI:PAROLA@SUNUCU/VERITABANI?sslmode=require
   → Host=SUNUCU;Database=VERITABANI;Username=KULLANICI;Password=PAROLA;SSL Mode=Require
   ```
   Bu değeri bir yere kaydetme; Adım 6.2'de doğrudan portala yapıştıracaksın.

### 5.1 Şema kayıtlarını kontrol et (API'yi ilk kez açmadan önce)

API açılışta `schema_migrations` tablosuna bakar ve orada kaydı olmayan betikleri (`backend/src/db/migrations/`) çalıştırır. "Schema only" branch'te tablolar gelir ama `schema_migrations` içindeki **kayıtlar gelmez**. Kayıt yoksa API `001_initial` betiğini yeniden çalıştırmaya çalışır, `providers` tablosu zaten olduğu için betik hata verir ve API başlamaz.

Aşağıdaki sorguları Neon **SQL Editor**'da, branch olarak **`ritma-azure`** ve geliştirmede kullandığın veritabanı seçiliyken **tek tek** çalıştır. Adım 1–6 yalnızca okur (`SELECT`), hiçbir şeyi değiştirmez. Beklenen sonuçlar `001_initial.sql` ve `002_client_search.sql` betiklerinden çıkarıldı.

**Adım 1. Şema kayıtları var mı?**
```sql
SELECT to_regclass('public.schema_migrations') AS tablo;
```
Sonuç boş değilse (`schema_migrations` yazıyorsa) kayıtlara bak:
```sql
SELECT id FROM schema_migrations ORDER BY id;
```
- `001_initial` ve `002_client_search` görünüyorsa **dur, bu bölümde başka bir şey yapma**.
- Tablo yoksa ya da boşsa Adım 2–6 ile şemanın eksiksiz geldiğini kontrol et.

**Adım 2. Eklenti** → 1 satır: `btree_gist`
```sql
SELECT extname FROM pg_extension WHERE extname = 'btree_gist';
```

**Adım 3. Sütunlar** → **0 satır** dönmeli. Dönen her satır eksik, fazla ya da farklı bir sütundur.
```sql
WITH expected (table_name, column_name, data_type, is_nullable) AS (VALUES
  ('providers','id','uuid','NO'), ('providers','email','text','NO'),
  ('providers','display_name','text','NO'), ('providers','password_hash','text','NO'),
  ('providers','slug','text','NO'), ('providers','session_length_minutes','integer','NO'),
  ('providers','working_hours','jsonb','NO'), ('providers','created_at','timestamp with time zone','NO'),
  ('clients','id','uuid','NO'), ('clients','provider_id','uuid','NO'),
  ('clients','full_name','text','NO'), ('clients','phone','text','NO'),
  ('clients','email','text','YES'), ('clients','birth_date','date','YES'),
  ('clients','gender','text','YES'), ('clients','created_at','timestamp with time zone','NO'),
  ('clients','full_name_folded','text','NO'),
  ('appointments','id','uuid','NO'), ('appointments','provider_id','uuid','NO'),
  ('appointments','client_id','uuid','NO'), ('appointments','start_at','timestamp with time zone','NO'),
  ('appointments','end_at','timestamp with time zone','NO'), ('appointments','status','text','NO'),
  ('appointments','source','text','NO'), ('appointments','cancel_token','text','NO'),
  ('appointments','cancelled_at','timestamp with time zone','YES'), ('appointments','cancelled_by','text','YES'),
  ('appointments','created_at','timestamp with time zone','NO')
), actual AS (
  SELECT table_name::text, column_name::text, data_type::text, is_nullable::text, column_default
  FROM information_schema.columns
  WHERE table_schema = 'public' AND table_name IN ('providers', 'clients', 'appointments')
)
SELECT coalesce(e.table_name, a.table_name) AS tablo,
       coalesce(e.column_name, a.column_name) AS sutun,
       CASE WHEN a.column_name IS NULL THEN 'eksik'
            WHEN e.column_name IS NULL THEN 'fazla'
            WHEN a.data_type <> e.data_type OR a.is_nullable <> e.is_nullable THEN 'tur ya da bos olabilme farkli'
            ELSE 'varsayilan deger var' END AS sorun
FROM expected e
FULL JOIN actual a ON a.table_name = e.table_name AND a.column_name = e.column_name
WHERE a.column_name IS NULL OR e.column_name IS NULL
   OR a.data_type <> e.data_type OR a.is_nullable <> e.is_nullable
   OR a.column_default IS NOT NULL;
```

**Adım 4. Kısıtlar** → tam olarak şu 12 satır (`c` denetim, `f` yabancı anahtar, `p` birincil anahtar, `u` tekil, `x` çakışma kuralı):
```sql
SELECT conrelid::regclass::text AS tablo, contype AS tur, count(*) AS adet
FROM pg_constraint
WHERE conrelid IN ('public.providers'::regclass, 'public.clients'::regclass, 'public.appointments'::regclass)
  AND contype IN ('p', 'u', 'f', 'c', 'x')
GROUP BY 1, 2 ORDER BY 1, 2;
```

| tablo | tur | adet |
|---|---|---|
| appointments | c | 4 |
| appointments | f | 2 |
| appointments | p | 1 |
| appointments | u | 1 |
| appointments | x | 1 |
| clients | c | 1 |
| clients | f | 1 |
| clients | p | 1 |
| clients | u | 2 |
| providers | c | 2 |
| providers | p | 1 |
| providers | u | 1 |

**Adım 5. Çakışma kuralı** → 1 satır; içinde `gist`, `tstzrange` ve `'Cancelled'` geçmeli. Aynı saate iki randevu yazılmasını veritabanı bu kuralla engeller.
```sql
SELECT pg_get_constraintdef(oid) FROM pg_constraint
WHERE conrelid = 'public.appointments'::regclass AND contype = 'x';
```

**Adım 6. İndeksler** → 3 satır; `providers_email_key` satırında `UNIQUE` ve `lower(email)` geçmeli.
```sql
SELECT indexname, indexdef FROM pg_indexes
WHERE schemaname = 'public'
  AND indexname IN ('providers_email_key', 'appointments_provider_start', 'appointments_provider_client')
ORDER BY indexname;
```

**Adım 7. Kayıtları işaretle (veritabanını değiştirir).** Yalnızca Adım 1'de kayıt yoksa **ve** Adım 2–6'nın hepsi beklendiği gibiyse çalıştır:
```sql
CREATE TABLE IF NOT EXISTS schema_migrations (id text PRIMARY KEY, applied_at timestamptz NOT NULL);
INSERT INTO schema_migrations (id, applied_at) VALUES ('001_initial', now()), ('002_client_search', now())
ON CONFLICT (id) DO NOTHING;
```
Bir adım beklenenden farklıysa Adım 7'yi çalıştırma, sonucu Claude'a göster.

**Not:** Adım 3–7, branch'in açıldığı 2026-12-13 şemasına (001 ve 002) göredir. Geliştirme veritabanında `003_client_phone_name` çalıştıktan sonra yeni bir "schema only" branch açılırsa şema 003'ü de içerir: `appointments` tablosunda `booked_name` ve `booked_email` sütunları olur, `clients` tablosunda tekil kısıt yerine `clients_provider_phone_name_key` indeksi bulunur ve Adım 7'ye `('003_client_phone_name', now())` satırı da eklenir. Bu durumda beklenen sonuçları Claude'la birlikte güncelle.

### 5.2 Demo hesabı yayına girmemeli

Yayında (Production) API demo hesabını kurmaz: hesap yalnızca Development'ta oluşturulur (`backend/src/Ritma.Api/Program.cs`). Ama giriş kodu ortama bakmaz. Bu veritabanına demo hesabı bir şekilde girerse, bilinen parolasıyla yayında giriş yapılabilir. Bunun olabileceği durumlar:
- Branch ileride **verisiyle birlikte** yeniden açılırsa ya da geliştirme verisi buraya kopyalanırsa.
- Yayındaki API'ye `ASPNETCORE_ENVIRONMENT=Development` ayarı verilirse (demo hesabı açılışta kurulur).
- Geliştirmedeki API'nin bağlantı değeri yanlışlıkla bu branch'i gösterirse.

Kontrol için SQL Editor'da `ritma-azure` branch'inde: `SELECT count(*) FROM providers WHERE email ILIKE '%@ritma.local';` → `0` olmalı.

**Test veritabanıyla karıştırma:** `ritma_test_database_marker` tablosunu bu branch'teki veritabanına **ekleme**. O tablo yalnızca testlerin silebileceği veritabanını işaretler.

**Neon kullanım sınırı:** Her branch'in kendi işlem birimi (compute) vardır ve ücretsiz plandaki aylık işlem süresini geliştirme branch'iyle paylaşır. Sınır aşılınca ücret mi çıkar, yoksa veritabanı mı durur, plana bağlıdır (doğrulanmadı). Neon konsolundaki kullanım sayfasından takip et.

---

## 6. Uygulama ayarları

Linux'ta iç içe ayar adları `__` (iki alt çizgi) ile yazılır. Örneğin `Frontend:BaseUrl` ayarı `Frontend__BaseUrl` olur.

Adresleri **`https://` ile, sonunda yol olmadan** yaz. Ritma adresin yalnızca kök olmasını ister; yol, sorgu ya da `#` olursa uygulama başlamaz.

### 6.1 Gizli olmayan ayarlar (MCP ile Claude girebilir ya da portalda sen)

| Uygulama | Ayar adı | Değer |
|---|---|---|
| ritma-api | `Frontend__BaseUrl` | `https://<frontend default domain>` |
| ritma-frontend | `Api__BaseUrl` | `https://<api default domain>` |

- **Claude ile:** Yeni oturumda iki adresi Claude'a ver ve "bu ayarları Azure MCP ile gir" de. Claude her değişiklikten önce onay ister. Bunun için `azure-dnx` kaydının `--read-only` olmadan eklenmiş olması gerekir (bkz. 3.2, Adım 2).
- **Portalda:** Uygulamayı aç → **Settings** → **Environment variables** → **App settings** sekmesi → **+ Add** → ad ve değeri gir → **Apply** → sayfanın altında **Apply** → **Confirm**.

`ASPNETCORE_ENVIRONMENT` ekleme. Ritma'nın bu yayında **Production** ortamında çalışması gerekiyor: demo hesabı yalnızca Development'ta yüklenir, gizli değer dosyası da Production'da okunmaz. Bu değişken hiç verilmezse ASP.NET Core zaten Production kullanır.

### 6.2 Veritabanı bağlantısı (yalnızca portalda, sen girersin)

1. `ritma-api` → **Settings** → **Environment variables** → **App settings** → **+ Add**.
2. Ad: `ConnectionStrings__Ritma`. Değer: Adım 5'teki Npgsql biçimindeki değer.
3. **Deployment slot setting** kutusunu boş bırak. **Apply** → **Apply** → **Confirm**.

Değeri **Connection strings** sekmesine değil, **App settings** sekmesine ekle. Ritma bu ayarı ortam değişkeni adıyla okuyor. Connection strings sekmesinin PostgreSQL türüyle uyumlu olup olmadığı doğrulanmadı.

**Değeri tırnak içine alma.** Gerçek kurulumda değer `"Host=…"` biçiminde girildiği için API açılışta "bağlantı değeri biçimi geçersiz" hatasıyla kapandı. Npgsql 11 ile sahte değerler üzerinde denendi:

| Değer biçimi | Sonuç |
|---|---|
| `Host=…;Database=…;Username=…;Password=…;SSL Mode=Require` | geçerli |
| Tamamı çift ya da tek tırnak içinde | **hata** |
| `postgresql://…` adres biçimi | **hata** |
| `channel_binding=require` (adres biçimindeki ad) | **hata**; `Channel Binding=Require` geçerli |
| Parolada tırnaksız `;` | **hata**; parola `'…'` içindeyse geçerli |

### 6.3 Başlatma komutu

Azure, yayın klasöründeki DLL'lerden hangisinin başlatılacağını kendisi bulmaya çalışır. Yanlış seçmesin diye komutu açıkça yaz:

| Uygulama | **Configuration** → **General settings** (yeni arayüzde **Settings** → **Configuration** → **Stack settings**) → **Startup Command** |
|---|---|
| ritma-api | `dotnet Ritma.Api.dll` |
| ritma-frontend | `dotnet Ritma.Frontend.dll` |

**Save** ile kaydet. Yayın çıktıları denendi: her uygulamada yalnızca bir `.runtimeconfig.json` var, yani otomatik bulma da büyük olasılıkla doğru çalışır. Komutu yine de yazmak daha güvenli.

### 6.4 HTTPS zorunluluğu

İki uygulamada da **Settings** → **Configuration** → **General settings** altındaki **HTTPS Only** ayarı **On** olmalı. Yeni uygulamalarda varsayılan değerin ne olduğu doğrulanmadı; kapalıysa aç ve kaydet.

---

## 7. GitHub Actions ile otomatik yayın

Kod, GitHub Actions ile yüklenir. Depodaki iki workflow:

| Dosya | Hedef uygulama | Test | Yayınlanan proje |
|---|---|---|---|
| `.github/workflows/deploy-api.yml` | `ritma-api` | `backend/Ritma.sln` | `backend/src/Ritma.Api/Ritma.Api.csproj` |
| `.github/workflows/deploy-frontend.yml` | `ritma-frontend` | `frontend/Ritma.Frontend.sln` | `frontend/src/Ritma.Frontend/Ritma.Frontend.csproj` |

**Ne zaman çalışırlar:** `main`'e bir değişiklik girince (PR merge edilince):
- API: `backend/**` altında ya da kendi workflow dosyasında bir değişiklik varsa. Şema betikleri (`backend/src/db/migrations/`) de bunun içinde.
- Frontend: `frontend/**` altında ya da kendi workflow dosyasında bir değişiklik varsa.
- İkisi birden: depo kökünde bütün .NET projelerini etkileyen bir dosya (`global.json`, `Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props`, `NuGet.config`) değişirse. Bu dosyalar bugün depoda yok.
- Elle: GitHub → **Actions** → workflow'u seç → **Run workflow** (branch: `main`).
- İki proje birbirine referans vermiyor; birindeki değişiklik diğerini yeniden yayınlamaz. Yalnızca belge ya da `CLAUDE.md` değişikliği hiçbir yayını başlatmaz.

**Her çalıştırmada:** önce testler çalışır. Biri düşerse yükleme yapılmaz. Testler geçerse paket hazırlanır, ayrı bir işte Azure'a OIDC ile giriş yapılır ve paket yüklenir. Yükleme bitince uygulama yeniden başlar. PostgreSQL testleri CI'da atlanır: workflow'a hiçbir veritabanı bağlantısı verilmez.

**Uygulama ayarlarına dokunmaz.** `ConnectionStrings__Ritma`, adres ayarları ve başlatma komutu (bölüm 6) portalda kalır.

**Eski dosyaların temizlenmesi:** OneDeploy varsayılan olarak pakette olmayan eski dosyaları silmez; ilk yayından kalan `signup-form.js` bu yüzden canlıda kalmıştı. Frontend workflow'unda `clean: true` vardır: `azure/webapps-deploy@v3` bu girdiyi tanımlar ve OneDeploy'a iletir, yükleme hedefi (`/home/site/wwwroot`) temizlenip paket yeniden açılır. Uygulama ayarları dosya olmadığı için etkilenmez; `/home/LogFiles` hedefin dışındadır (belgede açıkça yazmıyor, doğrulanmadı). Yayından sonra `/signup-form.js` 404, sayfa ve dosyalar 200 dönmelidir. API workflow'unda kalan eski dosya olmadığı için bu ayar yok.

### 7.1 Deployment Center'da Save'e basma

Deployment Center'daki GitHub Actions ekranı, **Save**'e basılınca kendi workflow dosyasını doğrudan `main`'e commit eder ve kök klasörde derlemeye çalışır (Ritma'da kök klasörde proje yok). Ekranı Save'e basmadan kapat. Workflow'lar depoya PR ile girer.

### 7.2 Azure'a giriş kimliği (OIDC, portalda sen yaparsın, bir kez)

GitHub Actions Azure'a parola ya da yayın profili olmadan, kısa ömürlü bir belirteçle (OIDC) girer. Bunun için tek bir **kullanıcı tarafından atanan yönetilen kimlik** (user-assigned managed identity) gerekir. Ücretsizdir.

1. Portalda **Managed Identities** → **+ Create**.
   - Subscription: `Azure subscription 1`, Resource group: `ritma-test`, Region: uygulamalarla aynı bölge (`Belgium Central`), Name: `ritma-github-deploy`.
   - **Review + create** → **Create**.
2. Kimliği aç → **Settings** → **Federated credentials** → **+ Add credential**.
   - Scenario: **GitHub Actions deploying Azure resources**.
   - Organization: `sevgiiaykir`, Repository: `ritma`, Entity: **Branch**, Branch: `main`.
   - Name: `ritma-main`. **Add**.
   - **Subject biçimi:** 2026-07-15'ten sonra açılan depolarda GitHub, subject'te sayısal Organization ID ve Repository ID kullanıyor (doğrulandı). Ritma deposu bu yeni biçimle kuruldu; ID'ler GitHub API'den alınır. Portalın eski (adlı) biçimi önermesi durumunda girişin düşeceği doğrulanmadı.
   - **Branch alanına yalnızca `main` yaz.** Gerçek kurulumda ilk denemede bu alana `ritma-main` yazıldı, sonra `main` olarak düzeltildi.
   - Bu kimliği yalnızca `sevgiiaykir/ritma` deposunun `main` branch'inde çalışan workflow'lar kullanabilir. Başka bir branch ya da PR'dan çalışan iş giriş yapamaz.
3. Yetkiyi **iki uygulamayla sınırla**. Her uygulama için ayrı ayrı (`ritma-api`, sonra `ritma-frontend`):
   - Uygulamayı aç → **Access control (IAM)** → **+ Add** → **Add role assignment**.
   - Role: **Website Contributor**. Members: **Managed identity** → `ritma-github-deploy`. **Review + assign**.
   - Rolü kaynak grubu ya da abonelik düzeyinde **verme**; yalnızca bu iki uygulamada olsun. Plan (`ritma-test-plan`) için rol gerekmez.
4. Kimliğin **Overview** sayfasından **Client ID** değerini kopyala.

### 7.3 GitHub'a kimlik numaralarını ekle (bir kez)

GitHub'da depo → **Settings** → **Secrets and variables** → **Actions** → **Variables** sekmesi → **New repository variable**:

| Ad | Değer |
|---|---|
| `AZURE_CLIENT_ID` | Adım 7.2'deki Client ID |
| `AZURE_TENANT_ID` | Portal → **Microsoft Entra ID** → **Overview** → **Tenant ID** (ya da kimliğin Overview sayfası) |
| `AZURE_SUBSCRIPTION_ID` | Portal → **Subscriptions** → `Azure subscription 1` → **Subscription ID** |

Bunlar parola değil, yalnızca kimlik numaraları; bu yüzden **Secrets** değil **Variables** sekmesine eklenir.

### 7.4 İlk yayından önce

Workflow'ları içeren PR merge edildiği anda iki yayın birden başlar. Merge'ten önce şunlar bitmiş olmalı:
- Bölüm 5.1 (şema kayıtları) ve bölüm 6 (ayarlar, bağlantı, başlatma komutu, HTTPS).
- Bölüm 7.2 ve 7.3.

Biri eksikse yayın yine yapılır ama uygulama açılmaz ya da giriş adımı hata verir. Eksik tamamlanınca workflow **Run workflow** ile yeniden çalıştırılır.

### 7.5 Yayını izleme

GitHub → **Actions** sekmesi. Her çalıştırmada **Test ve paket** ve **Azure'a yükle** adında iki iş görünür. İkisi de yeşilse yükleme tamamdır; **uygulamanın açıldığını göstermez**. Bölüm 8'deki kontrollere geç.

- Frontend testlerinden `ProxyTests.Method_IsPreserved` bazen kendiliğinden düşüyor (CLAUDE.md, "Bilinen sorunlar"). Düşerse **Re-run failed jobs** ile yeniden çalıştır.
- **Azure'a yükle** işi giriş adımında düşerse 7.2 ve 7.3'ü kontrol et: federated credential'daki depo ve branch adı, değişken adları ve iki uygulamadaki rol.

**Maliyet:** Kimlik ve F1 planı ücretsiz. Derleme GitHub'ın makinesinde yapılır. Depo herkese açıksa Actions ücretsizdir; gizliyse GitHub'ın aylık ücretsiz dakika sınırı geçerlidir (doğrulanmadı). Her çalıştırma birkaç dakika sürer.

---

## 8. Çalıştığını kontrol etme

Ücretsiz planda uygulama boşta kalınca uyur. İlk istekte açılması biraz sürebilir: gerçek kurulumda uykudan uyanan uygulamanın ilk yanıtı 40–70 saniye sürdü, sonraki istekler 1–2 saniye.

Ayrıntılı canlı test senaryoları (iki test danışmanıyla veri ayrımı, müşteri eşleştirme, iptal, kalıcılık, güvenlik ve mobil kontroller) `docs/testing/live-test-plan.md` içinde.

1. **API:** Tarayıcıda `https://<api default domain>/api/public/providers/yok` adresini aç. Ekranda `"status":404` içeren bir JSON hatası görünmeli. Bu, API'nin çalıştığını ve veritabanına bağlandığını gösterir: API veritabanına bağlanamazsa hiç açılmaz.
2. **Frontend:** `https://<frontend default domain>/` adresini aç. Tanıtım sayfası görünmeli.
3. **Kayıt:** **Giriş yap** → **Kayıt ol** ile yeni bir hesap aç. Demo hesabı bu yayında **yok**.
4. **Panel:** Bugün, Müşteriler, Takvim ve Ayarlar sekmelerini aç; bir müşteri ve bir randevu ekle.
5. **Danışan sayfası:** Ayarlar'daki rezervasyon linkini başka bir tarayıcıda (ya da gizli pencerede) aç, randevu al, sonra iptal linkiyle iptal et. Link frontend adresiyle başlamalı. Başka bir adresle başlıyorsa `Frontend__BaseUrl` ayarı yanlıştır.

İlk açılışta frontend 504 hatası verirse API hâlâ açılıyor olabilir. Bunun nedeni frontend'in API'den yanıt için 30 saniye beklemesi. Yarım dakika bekleyip sayfayı yenile.

---

## 9. Sorun çıkarsa: loglar

### Portal

1. Uygulama → **Monitoring** → **App Service logs** → **Application logging**: **File System** → **Save**.
   - Bu ayar 12 saat sonra kendiliğinden kapanır; gerekince yeniden aç.
2. **Monitoring** → **Log stream**. Uygulamanın konsol çıktısı burada görünür.
3. API açılırken `Ritma.Database` satırlarına bak. Veritabanına ulaşılamazsa nedeni burada yazar ve API başlamaz.

### Claude ile (MCP)

Gerçek kurulumda (2026-12-13 ve 2026-12-18, `--read-only` kayıtla) görülenler:

| Çalıştı | Çalışmadı ya da kullanılmaz |
|---|---|
| `subscription_list` (yalnızca `tenant` verilince) | `arm` araçları ("unexpected error") |
| `group_resource_list`, `role_assignment_list` | `resourcehealth` (abonelikte `Microsoft.ResourceHealth` kayıtlı değil, 409) |
| `appservice_webapp_get` (ama kota durdurmasını `Running` gösterdi; durum portalda okunur) | `appservice_webapp_diagnostic_diagnose` (boş tablo) |
| `appservice_webapp_deployment_get` | `appservice_webapp_settings_get-appsettings`: ayar **değerlerini** (bağlantı değeri dahil) döndürür, **kullanılmaz** |
| `monitor_metrics_batchquery`, `monitor_activitylog_list` | |

- "ritma-api ve ritma-frontend'in son günlerdeki istek, 5xx ve CPU metriklerini göster"
- "ritma-api'nin etkinlik günlüğünü göster"
- "ritma-api'yi yeniden başlat" (Claude önce onay ister; `--read-only` modunda yapılamaz)
- **Kota durumu** (`QuotaExceeded`) MCP'de doğru görünmüyor: portalda uygulamanın **JSON View**'ındaki `state` ve `usageState` değerlerine bakılır.

### Sık görülebilecek hatalar

| Belirti | Olası neden |
|---|---|
| Uygulama açılmıyor, logda `'Frontend:BaseUrl'` ya da `'Api:BaseUrl'` geçiyor | Adres ayarı eksik, `http(s)://` ile başlamıyor ya da sonunda yol var |
| Uygulama açılmıyor, logda `Ritma.Database` hatası var | Bağlantı değeri yanlış ya da Neon'a ulaşılamıyor |
| Frontend açılıyor ama kayıt ve girişte "API'ye ulaşılamadı" (502) | `Api__BaseUrl` yanlış ya da API kapalı |
| Kayıt ve girişte 429 hatası | İstek sınırı aşıldı (bkz. Bilinen sınırlar) |
| Logda "bağlantı değeri biçimi geçersiz" | Değer tırnak içinde ya da `postgresql://` biçiminde (bkz. 6.2) |
| Her istek 403 "This web app is stopped", portalda `QuotaExceeded` | F1 kotası aşıldı ya da durum temizlenmedi. Gerçek kurulumda kullanım 0 görünürken de oldu; kesin neden doğrulanmadı. CPU (Day) kotası UTC gece yarısı sıfırlanır. |
| Kayıt ekranında "Sunucu zamanında yanıt vermedi" | Frontend proxy'sinin 504'ü: API 30 saniyede yanıt vermedi (uykudan uyanıyor ya da açılamıyor). |
| İstekler 503 "Şu anda işleminizi tamamlayamıyoruz" | API çalışırken veritabanına ulaşamadı; nedeni `Ritma.Database` logunda yazar (gizli değer içermez). |

---

## 10. Bilinen sınırlar

Bunlar geçici test için kabul edilebilir. Gerçek canlıya almadan önce çözülmeleri gerekir.

- **İstek sınırı herkes için ortak (MVP sınırlaması).** API kullanıcının gerçek IP'sini yalnızca güvendiği proxy'den alır. Varsayılan olarak yalnızca aynı bilgisayara güvenir. Azure'da istekler API'ye Azure'un yük dengeleyicisinden gelir, bu yüzden API bütün kullanıcıları tek bir IP'den geliyor gibi görür. Kayıt, giriş ve linkten randevu için **dakikada toplam 10 istek** sınırı bütün kullanıcılar arasında paylaşılır. Birkaç kişiyle test edeceksen `ritma-api`'ye `RateLimiting__PermitPerMinute` ayarını (ör. `60`) ekleyebilirsin.
  - **Neden güvenli biçimde düzeltilmedi (MVP v1.0 kararı):** Frontend, isteği Azure'un yük dengeleyicisinden alır ve proxy'nin yazdığı `X-Forwarded-For` bu iç adresi taşır; kullanıcının gerçek IP'si uygulamaya güvenilir bir yoldan ulaşmaz. Azure'un iç adreslerine güvenmek için hangi IP aralıklarının kullanıldığı doğrulanmadı; yanlış bir aralık, istek sınırını sahte başlıkla atlatılabilir hâle getirir. Bu yüzden kural gevşetilmedi.
  - **Etkisi:** Birçok kullanıcı aynı dakikada kayıt, giriş ya da rezervasyon yaparsa bazıları 429 ("çok fazla istek") görebilir. Sınır, parola denemelerini ve toplu rezervasyonu yine yavaşlatır.
  - **Hafifletme:** Kullanıcı sayısı artarsa `ritma-api`'ye `RateLimiting__PermitPerMinute` ayarı (ör. `60`) eklenir; bu, tek bir kişinin deneme sayısını da artırır.
- **Giriş çerezi:** Production'da çerez her zaman `Secure`, `HttpOnly` ve `SameSite=Lax` işaretlidir (`CookieSecurePolicy.Always`, MVP v1.0). Daha önce işaret isteğin şemasına bağlıydı; 2026-12-18 canlı testinde `Secure` görülmüştü ama bu Azure'un ağ yapısına bağlıydı.
  - **`ASPNETCORE_FORWARDEDHEADERS_ENABLED` ayarını ekleme.** Bu ayar her kaynaktan gelen IP bilgisine güvenir ve istek sınırını atlatılabilir hâle getirir.
- **Güvenlik başlıkları:** Frontend bütün yanıtlara `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN` ve `Referrer-Policy: same-origin` ekler; Production'da `Strict-Transport-Security: max-age=31536000` de eklenir. API'nin kendi adresi yalnızca JSON döndürdüğü için bu başlıklar orada eklenmez. İçerik güvenlik politikası (CSP) MVP kapsamında yok.
- **Günde 60 dakika işlemci süresi.** F1 planında işlemci süresi uygulama başına ölçülür. Süre dolunca uygulama ertesi güne kadar durabilir.
- **Uyku ve yavaş ilk açılış.** F1 planında **Always On** yok. Uygulama boşta kalınca uyur, ilk istek yavaş olur.
- **Garanti yok.** Microsoft F1 planı için çalışma süresi garantisi (SLA) vermiyor ve bu planı canlı kullanım için desteklemiyor.
- **API kendi adresinden de açık.** `/api` istekleri frontend olmadan doğrudan API adresine de gönderilebilir. Geliştirmedeki gibi bütün kurallar (giriş, istek sınırı, JSON zorunluluğu) yine geçerli.
- **Log paylaşımı:** Çalışma sırasındaki veritabanı hataları artık yalnızca sabit bir nedenle loglanır (`feature/client-matching`). Yine de Log stream çıktısını paylaşmadan önce kontrol et; istek logu açılırsa yol ve sorgu (iptal anahtarı dahil) yazılabilir.

---

## 11. Güncelleme ve kapatma

**Yeni sürümü yükleme:** Değişiklik PR ile `main`'e girince ilgili workflow kendiliğinden çalışır (bölüm 7). Ayarlar ve veritabanı aynen kalır. Yeni bir şema betiği eklendiyse API açılırken onu da çalıştırır.

**Yeni şema betiği içeren yayından önce** (ör. `003_client_phone_name`):
- Betik açılışta, tek bir işlem içinde çalışır. Hata verirse hiçbir değişiklik kalmaz, ama API **açılmaz** ve `Ritma.Database` loguna yalnızca hata kodu yazılır. Bu durumda önceki sürüm GitHub'da **Run workflow** ile yeniden yüklenemez (workflow `main`'den çalışır); düzeltme yeni bir PR ile gelir.
- Betik bir kez çalıştıktan sonra eski sürümü geri yüklemek **önerilmez**: eski kod yeni şemayla uyumlu olmayabilir.
- İsteğe bağlı güvenlik ağı: Neon'da yayından hemen önce `ritma-azure`'dan bir yedek branch açmak (ör. `ritma-azure-before-003`). Geri dönmek gerekirse veriler oradan okunabilir.
- Betiğe özgü kontrol sorguları `docs/testing/live-test-plan.md` içinde.

**Tamamen kapatma:**
1. Portalda **Resource groups** → `ritma-test` → **Delete resource group**. Bu, iki uygulamayı ve planı birlikte siler.
2. Neon'da `ritma-azure` branch'ini sil: **Branches** → `ritma-azure` → menü → **Delete**. Geliştirme branch'ine dokunma.

**30 gün dolarken:** Uygulamalar kalsın istiyorsan hesabı Kullandıkça Öde aboneliğine geçir. İstemiyorsan hiçbir şey yapma; hesap ve uygulamalar kapanır.

---

## Kaynaklar

- [Azure ücretsiz hesap seçenekleri](https://azure.microsoft.com/en-us/pricing/purchase-options/azure-account?icid=app-service) · [Ücretsiz deneme SSS](https://azure.microsoft.com/en-us/pricing/free-trial-faq/)
- [App Service fiyatlandırma (F1 sınırları)](https://azure.microsoft.com/pricing/details/app-service/)
- [Hızlı başlangıç: ASP.NET uygulamasını App Service'e yükleme](https://learn.microsoft.com/azure/app-service/quickstart-dotnetcore)
- [ASP.NET Core uygulamasını App Service için yapılandırma](https://learn.microsoft.com/azure/app-service/configure-language-dotnetcore)
- [Zip ile yükleme](https://learn.microsoft.com/azure/app-service/deploy-zip) · [Portaldan Quick Deploy (Temmuz 2026)](https://azure.github.io/AppService/2026/07/30/quick-deploy-portal.html) · [Linux için Quick Deploy (Nisan 2026)](https://azure.github.io/AppService/2026/04/06/quickdeploy.html)
- [Tanılama loglarını açma](https://learn.microsoft.com/azure/app-service/troubleshoot-diagnostic-logs)
- [App Service on Linux SSS (başlatma komutu)](https://learn.microsoft.com/azure/app-service/faq-app-service-linux)
- [Azure MCP Server araçları: App Service](https://learn.microsoft.com/azure/developer/azure-mcp-server/tools/azure-app-service) · [Deploy araçları](https://learn.microsoft.com/azure/developer/azure-mcp-server/tools/azure-deploy) · [README (Claude Code kurulumu)](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/README.md) · [Kimlik doğrulama](https://github.com/microsoft/mcp/blob/main/docs/Authentication.md) · [Azure.Mcp NuGet paketi](https://www.nuget.org/packages/Azure.Mcp) · [Claude Code MCP ayarları](https://code.claude.com/docs/en/mcp)
- [Ücretsiz denemede App Service kota hatası (kullanıcı forumu)](https://learn.microsoft.com/en-us/answers/questions/2276763/cannot-create-free-or-basic-app-service-plan-in-az) · [Free Trial kota sınırları (kullanıcı forumu)](https://learn.microsoft.com/en-za/answers/questions/2087541/quota-limitations-for-appservice-plans-on-free-tri)
- [Neon: branch'ler](https://neon.com/docs/manage/branches) · [Neon: veritabanları](https://neon.com/docs/manage/databases)
