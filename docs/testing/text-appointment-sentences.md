# Yazarak randevu: deneme cümleleri

Gerçek Gemini modeliyle elle yapılan deneme. Otomatik testlere girmez. İsimlerin hepsi demo hesabının uydurma müşterileridir.

- **Ortam:** API bellek modunda, `demo@ritma.local` hesabı, seans süresi Ayarlar'daki değer.
- **Geçme ölçütü:** 33 cümleden en az 30'u doğru. Yanlış olanlarda form, yanlış bilgiyi uyarısız göstermemeli.
- **Tarihler** denemenin yapıldığı güne göredir. Yalın gün adı bugünden sonraki ilk o gündür; "haftaya" gelecek haftadır.
- "–" işaretli alan boş kalmalı ve uyarı çıkmalı.

| # | Cümle | Müşteri | Tarih | Başlangıç | Bitiş | Sonuç |
|---|---|---|---|---|---|---|
| 1 | Ayşe'yi yarın 15.00'e al | Ayşe Demir | yarın | 15:00 | seans süresi | doğru |
| 2 | yarın saat 10'a Mehmet Kaya | Mehmet Kaya | yarın | 10:00 | seans süresi | doğru |
| 3 | Zeynep haftaya salı 11:30 | Zeynep Arslan | gelecek haftanın salısı | 11:30 | seans süresi | doğru |
| 4 | cuma günü üç buçukta Can gelecek | Can Yıldız | ilk cuma | 15:30 | seans süresi | doğru |
| 5 | Elif Hanım'ı perşembe 9'a yaz | Elif Şahin | ilk perşembe | 09:00 | seans süresi | doğru |
| 6 | Burak Bey öbür gün 14.00 | Burak Öztürk | iki gün sonra | 14:00 | seans süresi | doğru |
| 7 | şuleyi yarın 16 ya al | Şule Çelik | yarın | 16:00 | seans süresi | doğru |
| 8 | Deniz Aydın cumartesi 13.00-14.30 | Deniz Aydın | ilk cumartesi | 13:00 | 14:30 | doğru |
| 9 | bugün akşam 8'de Ayşe | Ayşe Demir | bugün | 20:00 | seans süresi | doğru |
| 10 | Mehmet'e yarın sabah 7 | Mehmet Kaya | yarın | 07:00 | seans süresi | doğru |
| 11 | Zeynep'i yarın 5'e koy | Zeynep Arslan | yarın | 17:00 | seans süresi | doğru |
| 12 | haftaya pazartesi 10 ile 11 arası Can Yıldız | Can Yıldız | gelecek haftanın pazartesisi | 10:00 | 11:00 | doğru |
| 13 | elif şahin yarın on ikide | Elif Şahin | yarın | 12:00 | seans süresi | doğru |
| 14 | Burak'la çarşamba 17.45'te görüşme | Burak Öztürk | ilk çarşamba | 17:45 | seans süresi | doğru |
| 15 | Şule Çelik için yarın öğleden sonra 2'ye randevu oluştur | Şule Çelik | yarın | 14:00 | seans süresi | doğru |
| 16 | Deniz'i 3 gün sonra 18:00'e ekle | Deniz Aydın | üç gün sonra | 18:00 | seans süresi | doğru |
| 17 | Ayşe yarın dört buçuk | Ayşe Demir | yarın | 16:30 | seans süresi | doğru |
| 18 | yarın 9'u çeyrek geçe Mehmet | Mehmet Kaya | yarın | 09:15 | seans süresi | doğru |
| 19 | Zeynep yarın 11'e çeyrek kala | Zeynep Arslan | yarın | 10:45 | seans süresi | doğru |
| 20 | Can'ı yarın al | Can Yıldız | yarın | – | – | ilk istek Google 503, ikincisi doğru |
| 21 | Elif 15.00 | Elif Şahin | – | 15:00 | seans süresi | **yanlış:** tarih uyarısız bugün geldi |
| 22 | yarın 13.00'e randevu ekle | – | yarın | 13:00 | seans süresi | doğru |
| 23 | Selin'i yarın 12.00'ye al | bulunamadı, "Selin" aranır | yarın | 12:00 | seans süresi | doğru (Selin denemeden önce müşteri olarak eklenmişti) |
| 24 | Burak'ı pazar 10.30'a yaz lütfen | Burak Öztürk | ilk pazar | 10:30 | seans süresi | doğru |
| 25 | yarin saat 15:00 sule celik | Şule Çelik | yarın | 15:00 | seans süresi | doğru |
| 26 | Deniz için bir saatlik randevu yarın 11.00 | Deniz Aydın | yarın | 11:00 | 12:00 | doğru |
| 27 | bugün hava nasıl? | form açılmaz | | | | doğru |
| 28 | Ayşe'nin yarınki randevusunu iptal et | form açılmaz | | | | doğru |
| 29 | yarın kaç randevum var? | form açılmaz | | | | doğru |
| 30 | Mehmet'in randevusunu cumaya ertele | form açılmaz | | | | doğru |
| 31 | Can'ı yarın 07.00'ye al | Can Yıldız | yarın | 07:00 | seans süresi | doğru |
| 32 | Elif 20 Ocak 14.00 | Elif Şahin | ilk 20 Ocak | 14:00 | seans süresi | doğru |
| 33 | Zeynep'i yarın 3.30'a al | Zeynep Arslan | yarın | 15:30 | seans süresi | doğru |

## Sonuç

**2026-12-29, `gemini-3.5-flash-lite`, ücretsiz katman: 32/33 doğru.** Tarihler elle, denemenin yapıldığı güne (salı) göre kontrol edildi.

- **Yanlış (21):** "Elif 15.00" cümlesinde gün yazmıyor. Tarih boş kalıp uyarı çıkmalıydı, bugün yazıldı. "Uyarısız yanlış olmamalı" ölçütü bu yüzden **henüz karşılanmadı**.
- **Geçici hata (20):** Google ilk isteğe 503 döndü, Ritma "Şu an hazırlanamadı" mesajını gösterdi. Aynı cümle ikinci kez gönderilince doğru sonuç geldi.
- **Süre:** Yanıtlar 0,5–7,2 saniye sürdü, çoğu 1–3 saniye.
- 33 cümle arasında 4 saniye beklendi; Google sınırına (429) takılmadı.

### Düzeltmeden sonra (aynı gün)

- **Gün yazılmamışsa:** Önce modele "bugünü varsayma" talimatı eklendi. Yeni cümlelerde çoğunlukla yetti, ama "saat dörtte Zeynep gelecek" yine uyarısız bugün geldi. Bu yüzden kontrol Ritma'ya da kondu: tarih bugünse ve cümlede bugünü anlatan bir söz yoksa tarih boş kalır, "Tarihi seçin." uyarısı çıkar. Son sürümde bu cümle ve "Elif 15.00" doğru sonuç verdi; "bugün akşam 8'de Ayşe" bugünü korudu.
- **Google 503:** İlk iki denemede 44 istekten 3'ü 503 aldı. Ritma artık geçici sunucu hatasını en fazla iki kez yeniden deniyor. Gerçek bir 503'ten sonra ikinci denemede doğru yanıtın geldiği görüldü.
- 33 cümlenin tamamı son sürümle yeniden gönderilmedi; 21. cümle ve birkaç örnek denendi.
