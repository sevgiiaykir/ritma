# Depoların PostgreSQL'e taşınması: tasarım

Tarih: 2026-12-07
Dal: `feature/postgres-stores` (önerilen)

## Amaç ve neden

Ritma'nın verileri bugün bellekte duruyor ve sunucu yeniden başlayınca siliniyor. Önceki adımda (`2026-12-04-postgres-setup-design.md`) Neon bağlantısı, açılış kontrolü ve tablolar (`001_initial.sql`) hazırlandı; depoların tablolara yazması "sonraki ayrı adım" olarak bırakıldı. Bu adım o işi yapar: bağlantı değeri verildiğinde sağlayıcılar, müşteriler ve randevular PostgreSQL'de durur ve yeniden başlatmadan sonra kalır.

## Hedefler

1. `IProviderStore`, `IClientStore`, `IAppointmentStore` için PostgreSQL uygulamaları (`Ritma.Infrastructure/Postgres/`), elle yazılmış SQL ve `Npgsql` ile.
2. `ConnectionStrings:Ritma` **varsa** API bu depoları kullanır; veritabanına ulaşılamazsa ya da şema betikleri çalışmazsa **API başlamaz**. Değer **yoksa** bugünkü gibi bellek depolarıyla çalışır.
3. Türkçe karakter duyarsız müşteri araması veritabanında da bellekteki gibi çalışır.
4. Development'ta, veritabanıyla çalışılırken demo hesabı (`demo@ritma.local`) yoksa oluşturulur; varsa olduğu gibi kalır (müşterileri, randevuları ve oturumları korunur). Demo verisi yalnızca açıkça istenen ayrı bir işlemle sıfırlanır.
5. Depo testleri ayrı bir Neon test veritabanında çalışır; değer verilmezse "atlandı" görünür, diğer testler her zaman çalışır.
6. API'nin dışarıya verdiği yanıtlar (alanlar, tarih biçimi, hata mesajları) bellek ve veritabanı modunda aynıdır; frontend değişmez.

## Kapsam dışı

- Kilidin veritabanına taşınması (yaklaşım 2, aşağıda). Tek API sunucusu varsayılır.
- Birden fazla API sunucusu, canlıya alma ayarları (ertelendi).
- Bellekteki verinin veritabanına aktarılması (bellekte kalıcı veri yok).
- Frontend, sayfalar ve uç nokta değişiklikleri.

## Kaçınılacaklar (çalışsa bile başarısız sayılır)

- API açılışının veritabanındaki herhangi bir kaydı (demo hesabınınki dahil) kendiliğinden silmesi.
- Testlerin ya da demo sıfırlamanın geliştirme veritabanındaki **başka hesapların** verisini silmesi. Testler `ConnectionStrings:RitmaTest` ile `ConnectionStrings:Ritma` aynıysa çalışmayı reddeder.
- Bağlantı değeri verilmişken API'nin sessizce belleğe düşmesi (veriler kaybolur, kullanıcı fark etmez).
- Bağlantı metninin, parolanın, sunucu adının ya da kullanıcı adının loga, hata mesajına veya test çıktısına düşmesi (önceki tasarımdaki kural aynen geçerli; `DatabaseErrors` kullanılır).
- Claude'un gizli değer dosyasını okuması.
- Arama metnindeki `%` ve `_` karakterlerinin SQL `LIKE` joker karakteri gibi davranması ya da kullanıcı metninin SQL'e birleştirilmesi (her değer parametre olarak verilir).
- Bir sağlayıcının başka bir sağlayıcının verisini görebilmesi (her sorgu `provider_id` ile süzülür; iptal anahtarı araması hariç).

## Kısıtlar

- Yalnızca `Npgsql`; EF Core, Dapper vb. yok. `Ritma.Core` ASP.NET Core ve Npgsql türü kullanmaz.
- **Çalışmış betik değiştirilmez.** `001_initial.sql` olduğu gibi kalır; şema değişikliği `002_...sql` ile yapılır.
- Saatler `TimeProvider` ile; tarihler İstanbul'a göre (`RitmaTime`).
- xunit 2.9.3: koşullu atlama için yerleşik `Assert.Skip` yok; ek paket eklenmez.

## Yaklaşımlar

1. **Uygulama kilidi kalır, veritabanı yedekte (seçilen).** Depolar SQL ile yazılır; `IProviderLock` bugünkü süreç içi kilit (`InMemoryProviderLock`) olarak kalır. Çakışma kontrolü ve kayıt yine aynı kilit içinde yapılır. Kilit tek sunucuda yeterlidir; yine de çakışan bir kayıt veritabanına ulaşırsa `001`'deki `EXCLUDE` kuralı onu reddeder. En küçük ve en az riskli değişiklik.
2. **Kilidi veritabanı tutar** (`pg_advisory_xact_lock`). Kilit ve kayıt aynı veritabanı işleminde olur, birden fazla sunucuda doğrudur; ama servislerin depoları ortak bağlantı/işlem üzerinden çağırması gerekir, Core arayüzleri değişir, iş yaklaşık iki katına çıkar. Bugün kullanılmayan bir durum için. Reddedildi.

Kullanıcı 1'i seçti.

## Kullanıcının verdiği kararlar

- Bağlantı değeri varsa veritabanı zorunlu; ulaşılamazsa API başlamaz. Değer yoksa bellek.
- Depo testleri Neon'da ayrı bir test veritabanında (ya da dalında); adres gizli değer dosyasında ayrı adla (`ConnectionStrings__RitmaTest`). Değer yoksa bu testler atlanır.
- Demo hesabı veritabanında yoksa oluşturulur; varsa her API açılışında silinip yeniden oluşturulmaz, müşterileri, randevuları ve oturumları korunur. Demo verisi gerekirse kullanıcının ayrıca onaylayacağı bir işlemle sıfırlanır. (İlk taslaktaki "her açılışta sıfırlansın" kararının yerini aldı.)
- Kilit için yaklaşım 1.

## Tasarım

### Açılış ve kayıt (`Program.cs`, `ServiceCollectionExtensions`)

- Bağlantı değeri boş değilse `AddRitmaPostgres` veri kaynağını **ve** üç PostgreSQL deposunu kaydeder; `IProviderLock` her iki modda `InMemoryProviderLock`'tur. Değer yoksa `AddRitmaInMemory` çağrılır. İki mod aynı anda kaydedilmez.
- `DatabaseStartup.RunAsync` bağlantı ve şema adımında hata olursa artık uyarı yazıp devam etmez: hatayı `DatabaseErrors.Describe` ile loglar (`Error` düzeyi) ve API'nin başlamasını durdurur. Fırlatılan istisnanın mesajı da yalnızca sabit nedeni içerir (iç istisna eklenmez; gizli bilgi taşıyabilir). Değer yoksa bugünkü "veriler yalnızca bellekte" bilgisi kalır.
- Başarılı açılış logu bugünkü gibi: "Veritabanı bağlantısı başarılı." ve "Veritabanı şeması güncel (N yeni betik çalıştı)."

### Şema: `002_client_search.sql`

- `clients` tablosuna `full_name_folded text NOT NULL` eklenir: `TextFolding.Fold(FullName)` sonucu, C#'ta hesaplanıp depo tarafından yazılır (SQL'de Türkçe sadeleştirme yeniden yazılmaz, tek kaynak `TextFolding`). Mevcut satır olmaması beklenir (depolar henüz yazmadı); yine de betik var olan satırlarda hata vermemelidir (ör. geçici varsayılan, sonra varsayılanın kaldırılması).
- Gerekirse arama için dizin; müşteri sayıları küçük olduğundan zorunlu değil (builder'ın kararı).

### Depolar (`Ritma.Infrastructure/Postgres/`)

- Her depo `NpgsqlDataSource` alır, her çağrıda bağlantı açar, yalnızca parametreli SQL kullanır.
- **Sağlayıcı:** e-posta araması `lower(email) = lower($1)` (bellekteki büyük/küçük harf duyarsız karşılaştırmayla aynı; `providers_email_key` dizini kullanılır). `working_hours` `jsonb` olarak `System.Text.Json` ile yazılıp okunur; okunan değer yazılanla aynı olmalı (gidiş-dönüş testi).
- **Müşteri:** `SearchAsync` bellekteki davranışla aynı: sorgu boşsa hepsi; değilse sadeleştirilmiş ad sadeleştirilmiş sorguyu içeriyorsa ya da (sorguda rakam varsa) telefonun rakamları sorgunun rakamlarını içeriyorsa eşleşir; sadeleştirilmiş ada göre sıralı (`ORDER BY full_name_folded COLLATE "C"`, bellekteki `StringComparer.Ordinal` ile aynı), `limit` uygulanır. `LIKE` desenindeki `\`, `%`, `_` kaçırılır. `UpdateAsync` `full_name_folded`'ı da günceller. `gender` metin olarak (`Female`/`Male`/`Unspecified`), `birth_date` `date` olarak.
- **Randevu:** `ListAsync` `start_at >= $from AND start_at < $to`, `start_at`'a göre sıralı. `FindByCancelTokenAsync` sağlayıcı süzmeden (iptal linki için). Durum, kaynak ve iptal eden metin olarak.
- **Tarih-saat:** `timestamptz` UTC okunur. Depo, okuduğu `DateTimeOffset` değerlerini `RitmaTime.ToLocal` ile İstanbul ofsetine çevirir, böylece API yanıtlarındaki tarihler bellek moduyla aynı biçimde (`+03:00`) çıkar. `created_at`/`cancelled_at` için de aynısı.
- `UpdateAsync` satır bulunamazsa sessizce geçmez, istisna fırlatır (bellekte "ekle ya da değiştir" davranışı vardı; veritabanında güncellenmeyen satır bir hatadır).

### Veritabanı kuralı ihlalleri

- Core'a Npgsql'den bağımsız bir istisna eklenir (ör. `Ritma.Core.Data.StoreConflictException`, hangi kuralın ihlal edildiğini söyleyen bir türle: e-posta, slug, telefon, randevu çakışması). Depolar `23505` (benzersizlik) ve `23P01` (`EXCLUDE`) hatalarını bu istisnaya çevirir; kısıt adına göre tür belirlenir.
- Servisler bu istisnayı yakalayıp mevcut Türkçe hata sonucunu döner:
  - `ProviderService.RegisterAsync`: e-posta → "Bu e-posta ile kayıtlı bir hesap var." (eşzamanlı aynı e-posta kaydı). Slug çakışması → bir sonraki slug denenir (ya da aynı çakışma hatası; builder'ın kararı, sınırlı deneme ile).
  - `ClientService`: telefon → mevcut `DuplicatePhone` hatası (bu durumda var olan müşteri yeniden okunup hataya verilir).
  - `AppointmentService` / `BookingService`: randevu çakışması → mevcut çakışma hatası (rezervasyonda "Bu saat az önce doldu…"). Kilit tek sunucuda bunu zaten önlediğinden bu yol yedektir; kullanıcı 500 yerine bilinen mesajı görür.
- Bellek depoları bu istisnayı fırlatmaz; davranışları değişmez.

### Demo hesabı (`DemoSeeder`)

**Açılışta (Development):**
- `demo@ritma.local` hesabı **yoksa** bugünkü `SeedAsync` hesabı, 8 müşteriyi ve randevuları kurar.
- Hesap **varsa** hiçbir şey yapılmaz: sağlayıcı, müşteriler, randevular olduğu gibi kalır. Sağlayıcının `id`'si değişmediği için açık oturumlar (giriş çerezi) da geçerli kalır. Bugünkü kod bu durumda zaten `RegisterAsync`'in çakışma sonucunu görüp çıkıyor; bu davranış açıkça (hesap var mı kontrolüyle) yazılır ve test edilir.
- Bellek modunda davranış değişmez (veriler her açılışta boş olduğu için hesap her seferinde kurulur).
- Sonuç: zamanla demo randevuları geçmişte kalır ve E2E testlerinin eklediği müşteriler birikir. Bunlar bilerek kabul edilir; gerekirse aşağıdaki sıfırlama kullanılır.

**Sıfırlama (ayrı, açık bir işlem):**
- Yalnızca Development'ta ve veritabanı modunda, API bir komut satırı bayrağıyla başlatılınca çalışır: `dotnet run --project backend/src/Ritma.Api -- --reset-demo-data`. Bayrak yoksa hiçbir koşulda sıfırlama yapılmaz; başka ortamda ya da bellek modunda bayrak verilirse API sıfırlama yapmadan, nedenini söyleyen bir hatayla başlamaz.
- Sıfırlama **tek bir veritabanı işleminde** yalnızca demo sağlayıcısının randevularını ve müşterilerini siler (süzme o sağlayıcının `id`'si ile), sağlayıcı kaydını ve oturumları korur, sonra müşterileri ve randevuları bugüne göre yeniden kurar. Silinen müşteri ve randevu sayıları loga yazılır. Sonra API normal çalışmaya devam eder.
- Demo hesabı yoksa sıfırlama, hesabı oluşturmakla aynıdır.
- Bu iş Infrastructure'da PostgreSQL'e özgü küçük bir sınıfta durur (ör. `PostgresDemoReset`).
- Claude bu bayrakla API'yi yalnızca kullanıcının o seferlik açık onayıyla başlatır (`CLAUDE.md`'ye yazılır).

### Giriş sorunu incelemesi (2026-12-07)

Kullanıcı `ayse@ritma.demo` ile giriş yapamadığını ("E-posta veya parola hatalı") bildirdi. İnceleme, hiçbir kayıt silinmeden ve gizli değer ya da parola özeti gösterilmeden yapıldı:
- **Demo hesabının tutulduğu yer:** bellek. Bu adımdan önce, bağlantı değeri verilse bile API her zaman bellek depolarını kullanıyor (`Program.cs`: `AddRitmaInMemory()` koşulsuz; `AddRitmaPostgres` yalnızca bağlantı denemesi ve şema için veri kaynağı ekliyor). Neon'daki tablolara hiçbir kod yazmıyor.
- Kodda, ayarlarda ve belgelerde `ayse@ritma.demo` geçmiyor. Tek demo **sağlayıcı** hesabı `demo@ritma.local` / `demo1234`. "Ayşe Demir" demo hesabının bir **müşterisi** (e-postası `ayse.demir@ornek.tr`); müşteriler panele giriş yapmaz.
- Çalışan geliştirme sunucusunda (5030 üzerinden) `demo@ritma.local` ile giriş 200, `ayse@ritma.demo` ile 401 döndü.
- **Sonuç:** `ayse@ritma.demo` bu API sürecinde kayıtlı değil. Daha önce kayıt sayfasından açıldıysa, veriler bellekte olduğu için API yeniden başlayınca silindi. API "hesap yok" ile "parola yanlış" durumlarını bilerek aynı mesajla bildiriyor. Bu tasarım uygulanınca kayıt olan hesaplar yeniden başlatmadan sonra da kalacak.

### Testler

- **Mevcut testler** bağlantı değeri vermez → bellek modu; hepsi bugünkü gibi geçer. `DatabaseStartupTests`'teki "bağlanılamadı ama açıldı" beklentileri "başlamadı ve nedeni loglandı" olarak güncellenir; gizli değerin loga ve istisna mesajına düşmediği kontrolü korunur.
- **Depo testleri** (`Ritma.Api.Tests` içinde, `DotEnvFile`'ı kullanabilmek için; builder ayrı bir `Ritma.Infrastructure.Tests` projesini de seçebilir):
  - Test bağlantısı önce ortam değişkeni `ConnectionStrings__RitmaTest`'ten, yoksa gizli değer dosyasından (`DotEnvFile.Load`, aynı arama kuralı) okunur.
  - Değer yoksa testler kendi `Fact` niteliğiyle (`Skip` kurucuda ayarlanır) "atlandı" görünür ve atlama nedeni söylenir.
  - `RitmaTest` ile `Ritma` aynı değerse testler başarısız olur (atlanmaz) ve neden söylenir.
  - Test başlangıcında test veritabanındaki Ritma tabloları ve `schema_migrations` silinir, betikler baştan çalıştırılır (betiklerin boş veritabanında çalıştığı da böylece test edilir).
  - Kapsam: bellekteki depo testlerinin (`InMemoryStoreTests`) aynı davranışları; Türkçe arama, telefon rakamı arama, `%`/`_` kaçırma; sağlayıcılar arası ayrım; `working_hours` ve tarih gidiş-dönüşü (ofset `+03:00`); her kural ihlalinin doğru `StoreConflictException` türüne çevrilmesi; açılış tohumlamasının var olan demo hesabına dokunmaması (müşteri, randevu ve sağlayıcı `id`'si aynı kalır); sıfırlamanın yalnızca demo sağlayıcısının müşteri ve randevularını yenilemesi, sağlayıcı `id`'sini koruması ve başka bir sağlayıcının verisine dokunmaması.
- Bayrak kontrolü testleri: `--reset-demo-data` Development dışında ya da bellek modunda API'yi başlatmaz; bayrak yokken sıfırlama çağrılmaz.
  - Testler sıralı çalışır (ortak veritabanı); xunit koleksiyonu ile.
- `.env.example`'a `ConnectionStrings__RitmaTest` örnek değerle eklenir; açıklamada geliştirme veritabanından ayrı olması gerektiği yazılır.
- **Elle doğrulama (kullanıcı):** gizli değer dosyasında `ConnectionStrings__Ritma` ile iki sunucu açılır; giriş, müşteri ekleme, randevu ekleme yapılır, API yeniden başlatılır, veriler durur. E2E grupları (`today,clients,calendar,booking`) veritabanı modunda geçer. Neon gecikmesi yüzünden E2E'de daha uzun `--virtual-time-budget` gerekebilir.

### Belgeler

- `CLAUDE.md`: veriler artık bağlantı değeri varsa PostgreSQL'de; değer yoksa bellek; açılışta ulaşılamazsa API başlamaz; demo hesabının yalnızca yoksa kurulduğu ve `--reset-demo-data` ile sıfırlandığı (Claude yalnızca onayla çalıştırır); E2E'nin eklediği müşterilerin artık kalıcı olduğu; test veritabanı değeri ve atlama davranışı.

## Builder'a bırakılanlar

- Sınıf ve dosya adları, SQL'in tam yazımı, okuma kodu için ortak yardımcılar.
- Arama dizini gerekip gerekmediği.
- Slug çakışmasında yeniden deneme ayrıntısı.
- Depo testlerinin hangi test projesinde duracağı.

## Claude'un verdiği kararlar (kullanıcının kontrolü için)

- Türkçe arama için `full_name_folded` sütunu (`002`), değeri C#'ta `TextFolding` ile hesaplanır.
- Veritabanı kural ihlalleri Core'daki yeni bir istisna ile servislere taşınır ve bugünkü Türkçe mesajlara çevrilir (konuşmada "genel hata görür" denmişti; bu iş küçük olduğu için bilinen mesaj gösterilecek).
- Okunan tarihler İstanbul ofsetine çevrilir, API yanıtı iki modda aynı kalır.
- `UpdateAsync` satır bulamazsa hata fırlatır.
- Demo sıfırlamanın biçimi: ayrı bir komut satırı bayrağı (`--reset-demo-data`), yalnızca Development + veritabanı modunda; sağlayıcı kaydı ve oturumlar korunur, yalnızca müşteri ve randevular yenilenir.
- Test veritabanı değeri `ConnectionStrings__RitmaTest`; geliştirme değeriyle aynıysa testler başarısız olur.
