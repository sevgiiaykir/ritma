# Canlı test notu ve son test planı

Bu not Azure yayın rehberinden (`docs/deployment/azure-free-test.md`) ayrıdır: ürünle ilgili canlı test bulgularını ve yayından önce ve sonra yapılacak testleri toplar.

**Kurallar**
- Canlı veritabanına (Neon `ritma-azure`) yazan her test ayrıca onaylanır. Gerçek kayıtlar değiştirilmez ve silinmez.
- Test hesapları ve verileri ayırt edilebilir olmalı: e-posta `ritma-canli-test-<tarih>-a@example.com`, ad alanları `TEST ` ile başlar. `example.com` gerçek bir kişiye gitmez.
- API'de silme uç noktası yok. Kararlaştırıldığı üzere (2026-12-18) test verileri `TEST` etiketiyle kalır.
- Production'da kayıt, giriş ve linkten randevu için IP başına dakikada 10 istek sınırı var. Senaryolar sırayla ve yavaş çalıştırılır.

---

## 1. Canlı test bulguları (2026-12-18)

Kullanıcı Azure'da kayıt ve randevu akışlarını tarayıcıda denedi ve verilerin `ritma-azure`'a yazıldığını doğruladı. Görülen tutarsızlıklar ve alınan kararlar:

| Bulgu | Neden | Karar ve durum |
|---|---|---|
| Panelde doğum tarihi ve cinsiyet zorunlu, e-posta isteğe bağlıydı | Tasarım kararıydı (2026-11-29 tasarım belgesi) | İki akışta da yalnızca ad soyad ve telefon zorunlu. Doldurulan alanlar yine kontrol edilir. "Bilgileri eksik" etiketi kaldırıldı. |
| Rezervasyon linkinde e-posta zorunluydu | Tasarım kararıydı; e-posta hiçbir yerde kullanılmıyordu | E-posta isteğe bağlı; boş bırakılırsa `null` saklanır. |
| Linkten gelen kişi yalnızca telefonla eşleşiyordu | Tasarım kararıydı | Eşleşme **danışman + telefon + sadeleştirilmiş tam ad** ile yapılır (büyük-küçük harf, Türkçe karakter ve boşluk farkı yok sayılır). |
| Aynı telefonu paylaşan iki kişi karışıyordu: randevu ilk kişiye bağlanıyor, yazılan ad kayboluyor, ilk kişinin boş e-postasına ikinci kişinin e-postası yazılıyordu | Telefonla tek eşleşme + "boş e-postayı doldur" kuralı | Ad farklıysa yeni müşteri açılır. Var olan müşterinin kaydı rezervasyonla **hiç değişmez**. Formda yazılan ad ve e-posta randevuda saklanır (`booked_name`, `booked_email`) ve randevu ayrıntısında "Rezervasyonda yazılan" olarak görünür. |
| Panelde aynı telefonla ikinci kişi eklenemiyordu (409) | Telefon tekildi | Farklı adla eklenebilir; "Bu telefon numarası başka bir müşteride de kayıtlı." bilgisi gösterilir, kaydı engellemez. Aynı ad ve telefon yine 409 döner. |
| Tanıtım sayfasında çalışmayan "Erken erişim" formu vardı | Form bir servise bağlanmamıştı | Form kaldırıldı; yerine "Hesap oluştur" (`/app/register.html`) ve "Giriş yap" bağlantıları geldi. |
| Rezervasyon ve iptal sayfaları her hatayı "bulunamadı" diye gösteriyordu | İlk yükleme hatası ayırt edilmiyordu | Yalnızca 404 "bulunamadı" der; diğer hatalarda "Sayfa şu anda açılamadı" ve "Tekrar dene" görünür. |
| Çalışma sırasındaki veritabanı hataları loga ve Development'ta yanıta ayrıntıyla düşebiliyordu | Yalnızca açılış korunuyordu | 503 ve sabit Türkçe mesaj; logda yalnızca HTTP metodu ve sabit neden. |

**Danışmanlar arası ayrım değişmedi:** telefon araması, tekillik kuralı ve randevu bağı her zaman danışmana göre ayrılır.

---

## 2. Migration 003 (`003_client_phone_name`): yayından önce ve sonra

### Ne yapar

1. `clients.full_name_folded` içindeki boşluk dizilerini tek boşluğa indirir (yalnızca boşluk; Türkçe harf sadeleştirmesi SQL'de yapılmaz).
2. `clients_provider_id_phone_key` (danışman + telefon tekil) kısıtını kaldırır, yerine `clients_provider_phone_name_key` (danışman + telefon + sadeleştirilmiş ad) tekil indeksini koyar.
3. `appointments` tablosuna boş olabilen `booked_name` ve `booked_email` sütunlarını ekler.

Ayrıca API her açılışta `full_name_folded` değeri boş kalmış eski müşterileri C#'ta hesaplayıp doldurur (`ClientNameRepair`). Boş satır yoksa hiçbir şey yazmaz.

### Mevcut verilere etkisi

- Hiçbir satır silinmez. Müşteri adı, telefonu, e-postası, doğum tarihi, cinsiyeti ve randevular değişmez.
- Eski kural (danışman + telefon tekil) yenisinden daha katı olduğu için yeni indeks mevcut verilerle çakışamaz.
- Eski randevularda `booked_name` ve `booked_email` boş kalır; eski link randevularında yazılan adlar zaten hiç kaydedilmemişti, geri getirilemez.
- Test veritabanında 002'ye kadar kurulmuş, içinde veri olan bir şemada denendi (`Migration003Tests`): satır sayıları ve alanlar korundu, boşluklar düzeltildi, kısıt değişti, onarım boş adı doldurdu.

### Azure'da otomatik çalışması

- PR merge edilince API workflow'u çalışır; yeni API açılırken betik **tek işlem** içinde ve PostgreSQL kilidiyle (advisory lock) çalışır.
- Betik hata verirse hiçbir değişiklik kalmaz, ama API açılmaz. Logda `Ritma.Database` satırında yalnızca hata kodu görünür.
- Bir kez çalıştıktan sonra eski API sürümünü geri yüklemek önerilmez. Eski kod `ListByPhone` yerine tek telefon araması yapar; aynı telefonlu ikinci müşteri varsa yanlış kişiyi seçebilir.

### Geri dönüş yolu

1. **Merge'ten önce (önerilen):** Neon'da `ritma-azure`'dan yedek branch aç: **Branches** → **Create branch**, kaynak `ritma-azure`, ad `ritma-azure-before-003`, **verisiyle birlikte**. Bu branch'e `ritma_test_database_marker` tablosu eklenmez.
2. Betik hata verirse: veri değişmemiştir. Hata kodu düzeltilir, yeni PR ile yeniden yayınlanır.
3. Betik çalıştı ama ciddi bir sorun çıktıysa: yeni bir düzeltme PR'ı tercih edilir. Son çare olarak `ritma-api`'nin bağlantı değeri yedek branch'e çevrilir ve eski sürüm yayınlanır; bu durumda yedekten sonra girilen veriler yeni branch'te kalır.
4. Aynı telefonla ikinci müşteri açıldıktan sonra eski kısıt (`UNIQUE (provider_id, phone)`) geri konamaz.

### Yayından önce: salt okunur kontrol (kullanıcı, Neon SQL Editor, `ritma-azure`)

```sql
SELECT id FROM schema_migrations ORDER BY id;
-- beklenen: 001_initial, 002_client_search

SELECT count(*) AS toplam,
       count(*) FILTER (WHERE full_name_folded = '') AS bos_arama_adi,
       count(*) FILTER (WHERE full_name_folded ~ '\s\s|[^ \S]') AS bosluk_duzeltilecek
FROM clients;

SELECT conname FROM pg_constraint WHERE conname = 'clients_provider_id_phone_key';
-- beklenen: 1 satır

SELECT (SELECT count(*) FROM providers) AS danisman,
       (SELECT count(*) FROM clients) AS musteri,
       (SELECT count(*) FROM appointments) AS randevu;
-- sonuçları not et: yayından sonra aynı olmalı
```

Aynı sorgular geliştirme veritabanında da çalıştırılabilir. Geliştirme API'si yeni kodla ilk kez açıldığında 003 orada da çalışır.

### Yayından sonra: salt okunur kontrol

```sql
SELECT id FROM schema_migrations ORDER BY id;
-- beklenen: 001_initial, 002_client_search, 003_client_phone_name

SELECT (SELECT count(*) FROM providers), (SELECT count(*) FROM clients), (SELECT count(*) FROM appointments);
-- beklenen: yayından önceki sayılarla aynı

SELECT count(*) FROM clients WHERE full_name_folded = '';
-- beklenen: 0 (açılıştaki onarım doldurur)

SELECT indexname FROM pg_indexes WHERE indexname = 'clients_provider_phone_name_key';
SELECT column_name FROM information_schema.columns
WHERE table_name = 'appointments' AND column_name IN ('booked_name', 'booked_email');
```

---

## 3. Canlı API senaryoları (yayından sonra, yazma öncesi onayla)

İstekler frontend adresinden (`https://<frontend>/api/...`) yapılır. Her danışman için ayrı çerez dosyası kullanılır; çerez dosyaları geçici klasörde tutulur ve paylaşılmaz.

| # | Senaryo | Beklenen |
|---|---|---|
| 0 | `GET /api/public/providers/yok` (salt okunur) | 404 JSON |
| 1 | İki test danışmanı kaydı: `TEST Danışman A`, `TEST Danışman B` | 201 |
| 2 | Çıkış, giriş, `GET /api/auth/me`, yanlış parola | 200, 200, 200, 401 |
| 3 | A'ya müşteri: bütün alanlar dolu / yalnızca ad ve telefon | 201, 201 (`birthDate`, `gender`, `email` null) |
| 4 | A'da aynı telefon + aynı ad (harf ve boşluk farklı) / aynı telefon + farklı ad | 409 "Bu ad ve telefonla…" / 201 ve `sharesPhone: true` |
| 5 | A'ya panelden randevu, ardından çakışan randevu | 201, 409 |
| 6 | A'nın linkinden: kayıtlı ad ile, farklı ad ile, e-postasız | Eşleşme / yeni müşteri / 200; var olan müşterinin e-postası değişmez; randevuda `bookedName` dolu |
| 7 | Aynı telefon ve adla B'nin linkinden rezervasyon | B'de yeni müşteri; A'nın müşteri ve randevu listesi değişmez |
| 8 | B ile A'nın müşterisini ve randevusunu isteme | 404 |
| 9 | İptal linkiyle iptal, ikinci kez iptal, saatin yeniden açılması | 200, 409, saat listede |
| 10 | Kalıcılık: uygulama uyuyup uyandıktan sonra (ya da bir sonraki gün) aynı verileri okuma | Aynı veri |
| 11 | JSON olmayan gövde / oturumsuz istek / istek sınırı | 415 / 401 / 429 (istek sınırı denemesi ayrıca onaylanır, çünkü bir dakika boyunca o IP'den kayıt ve giriş engellenir) |

---

## 4. Son test planı (yayından önce, yerelde)

**Otomatik**
- `dotnet test backend/Ritma.sln` (PostgreSQL testleri yalnızca işaretli test veritabanında).
- `dotnet test frontend/Ritma.Frontend.sln`.
- Tarayıcı: `shared.test.html`; `panel.e2e.html?suite=today,clients,calendar,booking` hem varsayılan genişlikte hem `w=360` ile, API bellek modundayken.
- Yayın çıktısı: `wwwroot/tests/` ve `signup-form.js` yok, `r/page-error.js` var.

**Mobil (360 piksel)**
- Panel: Bugün, Müşteriler (liste, ayrıntı, ekleme), Takvim, Ayarlar yatay taşmaz (E2E kontrol ediyor).
- Rezervasyon ve iptal sayfası taşmaz; tanıtım sayfasında iki buton alt alta.
- Klavyeyle: sekmeler, randevu penceresi, müşteri formu, rezervasyon gün/saat düğmeleri.

**Hata mesajları (Türkçe)**
- 400 alan hataları formda alanın altında; 409 (aynı ad ve telefon, saat dolu, çakışan randevu); 429; 502/504 (proxy); 503 (veritabanı).
- Rezervasyon ve iptal sayfası: 404'te "bulunamadı", API kapalıyken "Sayfa şu anda açılamadı" + "Tekrar dene" (2026-12-18'de yerelde elle denendi).

**Güvenlik**
- Danışman ayrımı (başkasının kaynağına 404), telefon eşleştirmenin danışmana göre ayrılması.
- 415 (JSON olmayan yazma isteği), 401 (oturumsuz), 429.
- Çerez: `HttpOnly`, `SameSite=Lax`; Azure'da `Secure` işareti eksik (bilinen sınır, rehber bölüm 10).
- İptal anahtarı 43 karakter, tahmin edilemez; proxy loglarında yol ve sorgu yok; veritabanı hatası yanıtında ve logunda gizli değer yok (`RuntimeDatabaseErrorTests`).

---

## 5. Azure salt okunur kontroller (2026-12-18, Azure MCP)

- Abonelik erişimi tenant verilerek doğrulandı.
- 2026-12-13 12:00 – 2026-12-18 arası günlük toplamlar: `ritma-api` 161 istek, **0** 5xx, 24 4xx; `ritma-frontend` 192 istek, 1 5xx (2026-12-14 12:00 – 12-15 12:00 aralığında), 20 4xx.
- Etkinlik günlüğündeki son yönetim işlemi 2026-12-13 11:34–11:35 UTC: `ritma-api` uygulama ayarlarının kaydedilmesi (bağlantı değerindeki tırnakların kaldırılması) ve Start.
- 2026-12-18 curl: API `404` JSON, frontend `200`, frontend üzerinden `/api` `404` JSON.
