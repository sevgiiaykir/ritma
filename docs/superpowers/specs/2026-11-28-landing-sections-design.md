# Tanıtım sayfasının devamı: tasarım

Tarih: 2026-11-28

## Amaç ve neden

Ritma henüz yok. Bu sayfa fikri göstermek ve **ilgi ölçmek** için var. Başarı ölçütü şu: hedef kitleden insanlar sayfayı okuyup erken erişim listesine kaydoluyor ve kayıtlardan kimin ilgilendiği (meslek) ve sorun varsayımının doğru olup olmadığı (randevuları bugün nasıl yönettikleri) görülebiliyor.

Çıkış noktası olan sorun (kullanıcıdan): randevular WhatsApp'tan geliyor, iptaller ve unutulan seanslar çok.

## Hedefler / hedef olmayanlar

- **Hedef:** Ziyaretçi sorunu tanısın, Ritma'nın çözümünü anlasın, kaydolsun.
- **Hedef değil:** Fiyat, SSS, ekran görüntüleri, giriş/üyelik, ayrıntılı özellik listesi.
- **Başarısızlık sayılır:** Kayıtlar bir yerde birikmiyorsa, form klavyeyle veya mobilde kullanılamıyorsa, ya da sayfa henüz verilemeyecek sözler veriyorsa.

## Yaklaşımlar

Sayfa akışı için üç seçenek tarayıcıda taslak olarak gösterildi:

- A: Kısa ve doğrudan (hero, faydalar, kayıt). En hızlısı ama sorun dile getirilmiyor.
- B: Sorun, çözüm, kayıt.
- **C (seçilen):** Sorun, nasıl çalışır, kimler için, kayıt. B'den daha somut. Bedeli daha uzun bir sayfa ve ürünün akışına dair küçük bir taahhüt.

Kayıt yolu için: **sayfa içi form + form servisi (seçilen)**. Google Forms ziyaretçiyi siteden çıkarıyor, mailto ile ise kayıtları saymak zor.

Gönderim davranışı için: **sayfada teşekkür mesajı (seçilen)**. Servisin kendi sayfasına yönlendirmek tasarım bütünlüğünü bozuyor.

## Sayfa yapısı (yukarıdan aşağıya)

1. **Hero:** Mevcut hali korunuyor. Buton `#erken-erisim` adresine gitmeye devam ediyor.
2. **Tanıdık geldi mi? (`problem`)**: Başlık ve kısa bir WhatsApp benzeri yazışma (saat pazarlığı, son dakika iptali, gelmeyen danışan), altında tek cümle.
3. **Nasıl çalışır (`steps`)**: Üç numaralı adım: uygun saatlerini gir, linkini paylaş, hatırlatmaları Ritma göndersin.
4. **Kimler için (`audience`)**: Diyetisyen, koç, eğitmen, danışman. Her birine tek satırlık bir senaryo.
5. **Erken erişim (`signup`, `id="erken-erisim"`)**: Başlık, kısa açıklama, form.
6. **Alt bilgi (`footer`)**: "© 2026 Ritma".

## Kayıt formu

- Alanlar: **e-posta** (zorunlu), **meslek** (seçmeli: Diyetisyen / Koç / Eğitmen / Danışman / Diğer), **randevuları şu an nasıl yönetiyorsun** (seçmeli: WhatsApp veya telefon / Kâğıt ajanda / Bir uygulama / Diğer).
- Form servisi **henüz seçilmedi**. Servis adresi `index.html` içinde formun `action` değerinde tek bir yerde duracak ve yanına açıklama satırı konacak. Adres girilene kadar form gönderildiğinde "Kayıt henüz açık değil" benzeri bir mesaj gösterilecek, sessizce kaybolmayacak.
- `signup-form.js`: Formu `fetch` ile gönderir ve başarılı olursa formun yerine teşekkür mesajı koyar. Hata olursa mesaj formun altında görünür. Mesajlar `aria-live` ile ekran okuyuculara da duyurulur. JS çalışmazsa form normal yoldan gönderilir.
- Her alanın görünür bir etiketi (`<label>`) var, tarayıcının kendi doğrulaması (`required`, `type="email"`) kullanılıyor.

## Kısıtlar (CLAUDE.md)

Yalnızca HTML, CSS ve JS kullanılır. Kütüphane, npm veya derleme aracı eklenmez. Dosya adları İngilizce, metinler Türkçe olur. Sınıf adları `bolum__parca` biçiminde yazılır. Yeni renkler `:root` içine değişken olarak eklenir. Sayfa mobilde düzgün görünür ve klavyeyle kullanılabilir.

## Benim kararlarım (düzeltebilirsin)

- Bölüm metinlerinin ilk taslağını ben yazacağım. Hepsi `index.html` içinde, kolayca değiştirilebilir.
- WhatsApp yazışması gerçek bir WhatsApp ekranı taklidi olmayacak. Yalnızca baloncuk görünümü kullanılacak, logo veya marka kullanılmayacak. Baloncuk rengi için `:root` içine yeni değişkenler eklenecek.
- Bölümler sırayla açık ve hafif koyu zemin üzerinde gösterilecek. Bölümleri ayırmak için ek süsleme kullanılmayacak, dalga motifi yalnızca hero'da kalacak.
- Mobilde adım ve kitle kartları alt alta dizilecek.
- Hero'nun `<main>` etiketi bütün sayfayı saracak, hero kendi içinde bir `<section>` olacak. Böylece sayfada tek bir `main` bulunacak.

## Uygulayana kalanlar

Boşluk ölçüleri, kart görünümü, kırılım noktaları ve metinlerdeki ince ayarlar.
