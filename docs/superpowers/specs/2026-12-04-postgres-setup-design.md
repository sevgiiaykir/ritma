# PostgreSQL (Neon) hazırlığı: tasarım

Tarih: 2026-12-04
Dal: `feature/postgres-setup`

## Amaç ve neden

Ritma'nın verileri bugün bellekte duruyor ve sunucu yeniden başlayınca siliniyor. Canlıya almadan önce kalıcı bir veritabanı gerekiyor. Kullanıcı ücretsiz, barındırılan bir PostgreSQL olarak **Neon**'u seçti.

Bu adım yalnızca **zemini hazırlar**: paket, bağlantı değerinin okunması, bağlantının denenmesi ve tabloların oluşturulması. Depoların (`IProviderStore` vb.) tablolara yazması **sonraki ayrı adımdır**.

## Hedefler

1. `CLAUDE.md`'ye istisna: yalnızca `Npgsql` paketi, yalnızca `Ritma.Infrastructure` projesinde.
2. `ConnectionStrings__Ritma` değeri Development ortamında `.env` dosyasından okunur (paket eklenmeden).
3. API açılırken Neon'a bağlanır, `SELECT 1` çalıştırır, sonucu Türkçe loga yazar. `.env` değerinin doğruluğu bu satırdan anlaşılır.
4. Bağlantı çalışırsa numaralı SQL betikleri tabloları oluşturur; tablolar Neon panelinde görünür.
5. `dotnet test backend/Ritma.sln` geçer; testler Neon'a bağlanmaz.

## Hedef olmayanlar

- Depoların PostgreSQL'e taşınması, verinin kalıcı olması (sonraki adım).
- Demo verisinin Neon'a yazılması (bellekte kalır).
- `IProviderLock`'un veritabanı kilidine dönüşmesi (depo adımında).
- Canlıya alma ayarları (ertelendi).

## Kaçınılacaklar (çalışsa bile başarısız sayılır)

- Bağlantı metni, parola, sunucu adı ya da kullanıcı adı loga, hata mesajına veya test çıktısına düşerse.
- Claude'un `.env` dosyasını okuması (kural `CLAUDE.md` ve `.claude/settings.json` içinde).
- Testlerin ağ ya da Neon gerektirmesi.
- Uygulamanın davranışının (bellekteki depolar, demo verisi, uç noktalar) değişmesi.

## Kısıtlar

- Yalnızca `Npgsql` eklenir; EF Core, Dapper vb. yok. `Ritma.Core` değişmez.
- `.env` okuyucusu `Ritma.Api` içinde, paketsiz yazılır.
- Bağlantı kurulamasa da API açılır (depolar henüz bellekte). Tam geçişte bu kural sıkılaşacak.

## Yaklaşımlar (tabloların yönetimi)

| Yaklaşım | Artı | Eksi |
|---|---|---|
| **Numaralı betikler (seçildi)** | Her değişiklik yeni dosya (`002_…`); uygulama yalnızca çalışmamışları çalıştırır; veri korunur; geliştirme ve canlı aynı yoldan güncellenir | ~60 satır kod ve bir kayıt tablosu |
| Tek betik, "yoksa oluştur" | En basit | Var olan tabloyu değiştiremez; ilk değişiklikte yetmez |
| Elle çalıştırma (Neon paneli) | En az kod | Hangi betiğin çalıştığını takip etmek kullanıcıya kalır, canlıda unutulabilir |

Kullanıcı numaralı betikleri seçti: depo adımında tabloların değişmesi çok olası.

## Tasarım

### 1. `.env` okuyucusu — `Ritma.Api/Configuration/DotEnvFile.cs`

- Yalnızca **Development** ortamında çalışır. ("Testing"de ve Production'da okunmaz; canlıda değer gerçek ortam değişkeniyle verilir.)
- `ContentRootPath`'ten (`backend/src/Ritma.Api`) başlayıp üst klasörlere doğru ilk `.env` dosyasını bulur. Bulamazsa hiçbir şey yapmaz.
- Biçim: her satır `AD=DEĞER`. Boş satırlar ve `#` ile başlayanlar atlanır. Ayırıcı ilk `=`'dir (değerde `=` olabilir). Ad ve değerin başındaki/sonundaki boşluk kırpılır. Değer çift ya da tek tırnak içindeyse tırnaklar atılır. `AD` içindeki `__`, .NET kuralı gibi `:` olur.
- Bir ad süreçte **ortam değişkeni olarak zaten tanımlıysa** `.env` değeri yok sayılır (ortam değişkeni önceliklidir).
- Değerler `builder.Configuration.AddInMemoryCollection` ile eklenir.
- Hatalı satır (`=` yok, ad boş) varsa uygulama "`.env` dosyasının N. satırı geçersiz" hatasıyla başlamaz; **satırın içeriği mesaja yazılmaz**.

### 2. Paket ve kayıt — `Ritma.Infrastructure`

- `Ritma.Infrastructure.csproj`'a `Npgsql` (güncel kararlı sürüm) eklenir.
- `ServiceCollectionExtensions.AddRitmaPostgres(string connectionString)`: `NpgsqlDataSource`'u singleton olarak ve `RitmaDatabase`'i kaydeder. Bellekteki depolar kayıtlı kalır.
- `Program.cs`: `builder.Configuration.GetConnectionString("Ritma")` boş değilse `AddRitmaPostgres` çağrılır.

### 3. Açılış kontrolü — `Ritma.Infrastructure/Postgres/RitmaDatabase.cs`

`app.Build()` sonrası, demo verisinden önce `DatabaseStartup.RunAsync` çalışır:

1. Bağlantı değeri yoksa: Bilgi logu "Veritabanı bağlantı değeri yok (ConnectionStrings:Ritma); veriler yalnızca bellekte." Başka bir şey yapılmaz.
2. Bağlantı açılır, `SELECT 1` çalışır. Başarılıysa: "Veritabanı bağlantısı başarılı."
3. Betikler çalıştırılır (bkz. 4). Sonuç: "Veritabanı şeması güncel (N yeni betik çalıştı)."
4. Herhangi bir adım başarısızsa: Uyarı logu "Veritabanına bağlanılamadı: {neden}". API açılmaya devam eder.

`{neden}` **yalnızca** şu sabit Türkçe metinlerden biridir; istisnanın kendi mesajı asla yazılmaz (Npgsql mesajları sunucu adı, kullanıcı adı ya da bağlantı metninin bir parçasını içerebilir):

| Durum | Metin |
|---|---|
| Bağlantı metni ayrıştırılamadı (`ArgumentException`) | bağlantı değeri biçimi geçersiz (`Host=…;Database=…` biçimi beklenir) |
| `PostgresException` SqlState `28P01` / `28000` | kullanıcı adı ya da parola yanlış |
| `PostgresException` SqlState `3D000` | veritabanı bulunamadı |
| Diğer `PostgresException` | veritabanı hatası (kod: {SqlState}) |
| `NpgsqlException` (ağ, zaman aşımı, DNS) | sunucuya ulaşılamadı |
| Diğer | beklenmeyen hata ({istisna türü adı}) |

Bağlantı zaman aşımı Npgsql'in varsayılanıdır (15 sn); Neon'un uykudan uyanmasına yeter.

### 4. Numaralı betikler — `Ritma.Infrastructure/Postgres/Migrations/*.sql`

- Betikler projeye **gömülü kaynak** (`EmbeddedResource`) olarak eklenir; ad biçimi `NNN_aciklama.sql`, ada göre sıralı çalışır.
- Kayıt tablosu: `schema_migrations (id text PRIMARY KEY, applied_at timestamptz NOT NULL)`.
- Çalıştırma tek bir işlem (transaction) içindedir: `pg_advisory_xact_lock(<sabit sayı>)` alınır (aynı anda açılan iki API aynı betiği iki kez çalıştırmasın), kayıt tablosu yoksa oluşturulur, kayıtlı olmayan betikler sırayla çalıştırılır ve kaydedilir. Bir betik başarısız olursa hiçbiri kaydedilmez, tümü geri alınır.
- Kural: çalışmış bir betik **değiştirilmez**; değişiklik yeni numaralı betikle yapılır. Bu kural `CLAUDE.md`'ye eklenir.

### 5. İlk betik — `001_initial.sql` (onay gerekiyor)

Enum'lar metin olarak (C# adlarıyla, API JSON'u gibi) tutulur. Saatler `timestamptz`.

```sql
CREATE EXTENSION IF NOT EXISTS btree_gist;

CREATE TABLE providers (
    id                      uuid        PRIMARY KEY,
    email                   text        NOT NULL,
    display_name            text        NOT NULL,
    password_hash           text        NOT NULL,
    slug                    text        NOT NULL UNIQUE CHECK (slug ~ '^[a-z0-9-]+$'),
    session_length_minutes  integer     NOT NULL CHECK (session_length_minutes > 0),
    working_hours           jsonb       NOT NULL,
    created_at              timestamptz NOT NULL
);
-- Bellekteki depo e-postayı büyük/küçük harf duyarsız karşılaştırıyor.
CREATE UNIQUE INDEX providers_email_key ON providers (lower(email));

CREATE TABLE clients (
    id           uuid        PRIMARY KEY,
    provider_id  uuid        NOT NULL REFERENCES providers (id),
    full_name    text        NOT NULL,
    phone        text        NOT NULL,          -- normalize edilmiş
    email        text,
    birth_date   date,
    gender       text        CHECK (gender IN ('Female', 'Male', 'Unspecified')),
    created_at   timestamptz NOT NULL,
    UNIQUE (provider_id, phone),
    UNIQUE (provider_id, id)                     -- randevu bağının aynı sağlayıcıda kalması için
);

CREATE TABLE appointments (
    id            uuid        PRIMARY KEY,
    provider_id   uuid        NOT NULL REFERENCES providers (id),
    client_id     uuid        NOT NULL,
    start_at      timestamptz NOT NULL,
    end_at        timestamptz NOT NULL,
    status        text        NOT NULL CHECK (status IN ('Scheduled', 'Attended', 'NoShow', 'Cancelled')),
    source        text        NOT NULL CHECK (source IN ('Panel', 'BookingLink')),
    cancel_token  text        NOT NULL UNIQUE,
    cancelled_at  timestamptz,
    cancelled_by  text        CHECK (cancelled_by IN ('Provider', 'Client')),
    created_at    timestamptz NOT NULL,
    CHECK (end_at > start_at),
    -- Randevu yalnızca aynı sağlayıcının müşterisine bağlanabilir.
    FOREIGN KEY (provider_id, client_id) REFERENCES clients (provider_id, id),
    -- Aynı sağlayıcının iptal edilmemiş randevuları çakışamaz (AppointmentRules.Overlaps ve BlocksTime ile aynı).
    EXCLUDE USING gist (provider_id WITH =, tstzrange(start_at, end_at, '[)') WITH &&)
        WHERE (status <> 'Cancelled')
);
CREATE INDEX appointments_provider_start ON appointments (provider_id, start_at);
CREATE INDEX appointments_provider_client ON appointments (provider_id, client_id);
```

`working_hours` JSON biçimi depo adımında belirlenir; sütun bu adımda yalnızca vardır.

### 6. Testler

`Ritma.Api.Tests` içinde, ağ gerektirmeyen testler:

- **`.env` ayrıştırma:** yorum/boş satır, ilk `=`'den bölme, tırnak atma, `__` → `:`, hatalı satırda hata mesajının satır numarası içerip satır içeriğini içermemesi.
- **Dosya arama:** geçici klasör ağacında üst klasördeki `.env`'in bulunması, en yakının seçilmesi, dosya yoksa hiçbir şey olmaması.
- **Ortam değişkeni önceliği:** aynı ad ortam değişkeni olarak varsa `.env` değerinin kullanılmaması.
- **Testing ortamında `.env` okunmaması** (mevcut `RitmaFactory` ile).
- **Bağlantı yokken açılış:** bağlantı değeri yokken API açılır, bilgi logu yazılır (mevcut testler zaten bu durumda).
- **Gizli değer loglanmaz:** `RitmaFactory`'den türetilen bir factory, `ConnectionStrings:Ritma = "Host=gizli-sunucu.invalid;Username=gizli-kullanici;Password=gizli-parola"` verir. Loglar test içi bir `ILoggerProvider` ile toplanır. API açılır, uyarı logu yazılır ve hiçbir log satırında `gizli` geçmez. (`.invalid` alan adı DNS'te hiç çözülmez; dış ağa istek gitmez.) Güvenlik kuralı gereği, kod geçici olarak istisna mesajını loglayacak şekilde bozulup testin başarısız olduğu görülür, sonra geri alınır.
- **Betik listesi:** gömülü betiklerin bulunması, ada göre sıralı olması, `001_initial.sql`'in ilk olması.

**Test edilemeyen:** Betiklerin gerçek PostgreSQL'de çalışması ve çakışma kısıtı otomatik testte denenmez (ağ/Neon yok). Bunlar kullanıcının Development'ta API'yi çalıştırması ve Neon panelinde tabloları görmesiyle doğrulanır.

### 7. Belgeler

- `CLAUDE.md`: Npgsql istisnası (Teknoloji ve Yasaklar), `.env` okuma kuralı (yalnızca Development, ortam değişkeni öncelikli), betik kuralı (çalışmış betik değişmez), açılış logu, "veriler bellekte" notunun "tablolar var, depolar henüz bellekte" olarak güncellenmesi.

## Doğrulama (iş bitti sayılır)

1. `dotnet test backend/Ritma.sln` geçer.
2. Kullanıcı `dotnet run --project backend/src/Ritma.Api` çalıştırır; logda "Veritabanı bağlantısı başarılı." ve "Veritabanı şeması güncel (1 yeni betik çalıştı)." görünür. İkinci çalıştırmada "0 yeni betik".
3. Neon panelinde `providers`, `clients`, `appointments`, `schema_migrations` tabloları görünür.

## Uygulayıcıya bırakılanlar

- Sınıf ve metot adlarının ayrıntısı, log kategorisi.
- Npgsql'in tam sürümü (yazıldığı günkü güncel kararlı sürüm).
- Advisory lock için sabit sayı.
