# Yazarak randevu ekleme: tasarım

Tarih: 2026-12-28. Durum: 2026-12-29'da onaylandı ve kodu yazıldı; gerçek Gemini ile deneme bekliyor. Plan: `docs/superpowers/plans/2026-12-29-text-appointment.md`.

## Amaç

Danışman panele "Ayşe'yi yarın 15.00'e al" yazar, randevu formu dolu açılır. Danışman kontrol edip kaydeder. Şimdilik amaç, özelliği ek ücret ödemeden geliştirmek ve denemektir.

## Kararlar

Kullanıcının kararları:

- Yazarak randevu ekleme yapılacak, metni yapay zekâ yorumlayacak.
- Mümkünse hiç ek ücret ödenmeyecek; geliştirme ve deneme Azure F1'de olacak.
- Google Gemini'nin ücretsiz katmanı kullanılacak, özellik yalnızca test hesabında açık olacak.

Tasarımla birlikte onaylananlar:

- Model `gemini-3.5-flash-lite`: ücretsiz, JSON çıktısı destekliyor, duyurulmuş kapanış tarihi yok. Yetersiz kalırsa `gemini-3.8-flash`.
- Yeni paket eklenmez, Gemini'ye .NET'in `HttpClient`'ı ile gidilir.

## Kapsam dışı

- Randevuyu onaysız kaydetmek; yazarak iptal etmek, ertelemek ya da müşteri oluşturmak.
- Sesle komut, WhatsApp bağlantısı.
- Randevudan bir saat önce e-posta (ayrı iş; önce kime gideceği netleşecek).
- Gerçek danışmanlara açmak (aşağıda "Gerçek kullanıma geçiş").

## Değerlendirilen yollar

| Yol | Değerlendirme |
|---|---|
| **A. AI yalnızca metni ayrıştırır, gerisini Ritma yapar (önerilen)** | AI'a en az bilgi gider; yanlış anlarsa sonuç yalnızca yanlış dolmuş bir form olur. |
| B. AI'a müşteri listesi ve takvim de verilir | Eşleştirme kolaylaşır, ama bütün danışan bilgileri dışarı gider. |
| C. AI'sız, kurallarla ayrıştırma | Ücretsiz ve gizli, ama Türkçe yazım çeşitliliğinde kırılgandır. |

## Kullanıcı ne görür?

**Randevular** sekmesinde başlığın altında:

```
┌─────────────────────────────────────────────┐
│ Ayşe'yi yarın 15.00'e al           [Hazırla] │
└─────────────────────────────────────────────┘
Deneme özelliği: gerçek danışan bilgisi yazmayın.
```

**Hazırla** mevcut "Randevu ekle" formunu dolu açar. Üstte yazılan cümle ve varsa uyarılar görünür. **Randevu ekle** butonuna basılmadan hiçbir şey kaydedilmez.

| Durum | Form |
|---|---|
| Tek müşteri tam eşleşti | Müşteri, tarih ve saat dolu |
| Yalnızca benzer ad var ("Ayşe" yazıldı, "Ayşegül" kayıtlı) | Benzer adlar listelenir, hiçbiri seçili gelmez, uyarı çıkar |
| Birden çok müşteri eşleşti | Eşleşenler listelenir, danışman seçer |
| Müşteri bulunamadı | Arama kutusunda yazılan ad durur; "Yeni müşteri" elle eklenir |
| Tarih ya da saat yazılmamış | Alan boş kalır, "Saati seçin" gibi bir uyarı çıkar |
| Yazılan bitiş saati kullanılamıyor | Seans süresi kullanılır, "Bitiş saatini kontrol edin." uyarısı çıkar; başlangıç 23.55 ya da sonrasıysa bitiş boş kalır |
| Saat dolu | Form açılır, hangi randevuyla çakıştığı yazılır |
| Tarih geçmişte | Form açılır, uyarı çıkar |
| Cümle randevuyla ilgili değil | Form açılmaz: "Bundan bir randevu çıkaramadım. Örnek: Ayşe'yi yarın 15.00'e al" |

Bitiş saati yazılmamışsa Ayarlar'daki seans süresi kullanılır.

## Nasıl çalışır?

1. Panel cümleyi `POST /api/appointments/draft` ile API'ye gönderir (`{ "text": "…" }`, en çok 300 karakter).
2. API, Gemini'ye yalnızca **cümleyi** ve bugünden başlayan 14 günün tarih–gün adı listesini gönderir. Liste, "salı" ya da "yarın" için AI'ın tarih hesabı yapmasını önler.
3. Gemini sabit bir JSON şemasına göre döner: randevu isteği mi, müşteri adı (eksiz: "Ayşe"), tarih, başlangıç, varsa bitiş. Bulamadığı alan boş kalır.
4. Ritma her alanı yeniden doğrular, müşteriyi `TextFolding` ile kendi kayıtlarında arar ve mevcut çakışma kuralıyla saati kontrol eder.
5. Panel formu açar. Kayıt, bugünkü `POST /api/appointments` ucuyla yapılır; bütün kurallar orada yeniden çalışır.

Saat "3'te" gibi belirsizse 1–7 arası öğleden sonra sayılır; "07.00" gibi yazılmış saat olduğu gibi alınır. Listede olmayan "20 Ocak" gibi bir tarih için bugünden sonraki ilk o tarih kullanılır. Danışman hepsini formda görür ve düzeltebilir.

**Sağlayıcı değiştirilebilir:** Core'da bir arayüz (metin → ayrıştırılmış istek), API'de Gemini uygulaması olur. Ücretli Gemini'ye ya da Claude'a geçiş yalnızca bu uygulamayı etkiler.

## Ayarlar

| Ayar | Anlamı |
|---|---|
| `Gemini:ApiKey` | Gizli. Yoksa özellik kapalıdır, kutu görünmez |
| `Gemini:AllowedEmails` | Özelliği görecek hesaplar (virgülle). Anahtar varken boşsa API başlamaz; böylece yanlışlıkla herkese açılmaz |
| `Gemini:Model` | Varsayılan `gemini-3.5-flash-lite` |

İzin listesinde olmayan hesap kutuyu görmez, uca doğrudan istek atarsa 404 alır.

## Güvenlik ve gizlilik

- Anahtar yalnızca sunucudadır; `x-goog-api-key` başlığında gider, adrese ve loga yazılmaz.
- AI'a müşteri listesi, telefon, e-posta, takvim ve hesap bilgisi gönderilmez.
- Yazılan cümle ve Gemini'nin yanıtı saklanmaz, loglanmaz; `Ritma.Assistant` loguna yalnızca sabit nedenler, HTTP durum kodu ve hata türünün adı yazılır.
- Gemini'nin çıktısı güvenilmeyen veri sayılır: yalnızca form doldurur, bir işlem başlatamaz.
- Eşleştirme yalnızca giriş yapan danışmanın müşterilerinde yapılır.
- Danışman başına günde 50 istek sınırı vardır. Sayaç bellektedir, sunucu yeniden başlayınca sıfırlanır; ücretsiz katmanda bu yeterlidir.

## Hatalar

Hiçbir durumda normal randevu ekleme etkilenmez.

| Durum | Kullanıcıya mesaj |
|---|---|
| Google sınırı doldu (429) | "Yazarak ekleme şu an dolu. Randevuyu formdan ekleyebilirsiniz." |
| Yeniden denemelere rağmen geçici sunucu hatası, 10 saniyede yanıt yok ya da Google'a ulaşılamıyor | "Şu an hazırlanamadı. Randevuyu formdan ekleyebilirsiniz." |
| Anahtar geçersiz | Aynı mesaj; nedeni loga yazılır |
| Yanıt şemaya uymuyor | "Bundan bir randevu çıkaramadım…" |

Google'ın geçici sunucu hataları (5xx) 1 ve 2 saniye beklenerek en fazla iki kez yeniden denenir; toplam süre 15 saniyeyi geçmez ve danışmanın günlük hakkından bir kez düşer. Diğer hatalar (429 dahil) tekrarlanmaz. Bu kural 2026-12-29'daki gerçek denemede 44 istekten 3'ü 503 alınca eklendi; önceden hiç tekrar yoktu.

## Bittiğinin ölçütü

- Yukarıdaki durumlar, izin listesi ve gizlilik kuralları sahte bir Gemini sunucusuyla otomatik testlerden geçer; güvenlik kuralları geçici olarak bozulup testin düştüğü görülür.
- 33 uydurma Türkçe cümle gerçek modelle elle denenir ("yarın", "haftaya salı", "15.00", "üç buçukta", eksik saat, ilgisiz cümle). En az 30'u doğru doldurulmalı; kalanlarda form yanlış bir şeyi uyarısız kesinmiş gibi göstermemeli. Sonuç yetersizse `gemini-3.8-flash` denenir. Bu deneme otomatik testlere girmez.
- 360 piksel genişlikte ve klavyeyle kullanılabilir.
- Kullanıcı yerelde, sonra canlıda test hesabıyla dener.

## Gerçek kullanıma geçiş

Google'ın koşullarına göre ücretsiz katmanda yazılanlar Google ürünlerini geliştirmekte kullanılabilir, insanlarca okunabilir ve kişisel bilgi gönderilmemelidir. Bu yüzden gerçek danışmanlara açmadan önce:

- Ücretli katmana (Gemini ya da Claude) geçilir ve harcama sınırı konur.
- Gizlilik politikası yazılır, KVKK (yurt dışına aktarım dahil) için uzman görüşü alınır.
- Sağlık alanındaki kullanıcılar için Google'ın klinik kullanım yasağı netleştirilir.

## Planlamada netleşecekler

- **Netleşti (2026-12-29):** Google yeni projelere `interactions` ucunu öneriyor, o kullanılacak. Bu uç istekleri varsayılan olarak saklıyor (ücretsiz katmanda 1 gün); `store: false` ile kapatılacak. Bu, ücretsiz katmandaki verinin ürün geliştirmede kullanılması koşulunu değiştirmez. ([Interactions](https://aistudio.google.com/docs/interactions-overview))
- Hesaba tanınan gerçek ücretsiz sınırlar: Google belgede yayımlamıyor, kullanıcı AI Studio'da görecek.

## Kaynaklar (2026-12-28'de okundu)

- [Fiyatlar](https://aistudio.google.com/docs/pricing), [Sınırlar](https://aistudio.google.com/docs/rate-limits), [Koşullar](https://aistudio.google.com/docs/terms)
- [Model](https://aistudio.google.com/docs/models/gemini-3.5-flash-lite), [JSON çıktısı](https://aistudio.google.com/docs/structured-output), [Kapanış tarihleri](https://aistudio.google.com/docs/deprecations)
