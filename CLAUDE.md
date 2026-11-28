# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Proje Özeti

Ritma; danışman, koç, eğitmen, diyetisyen gibi serbest çalışan hizmet sağlayıcılar için bir randevu ve müşteri takip sistemi olacak. Ürünün kendisi henüz yok. Şu an projede sadece tanıtım sayfası (landing page) var. Amacı fikri göstermek ve erken erişim kayıtlarıyla ilgi ölçmek. Sayfa yukarıdan aşağıya şu bölümlerden oluşuyor:

- **Hero** (`.hero`): hedef kitle satırı, "Ritma" başlığı, slogan, "Erken erişim için kaydol" butonu.
- **Tanıdık geldi mi?** (`.problem`): mesajlaşma baloncuklarıyla sorun (randevu pazarlığı, iptaller, unutulan seanslar). Baloncuklar gerçek bir uygulamayı taklit etmez; logo veya marka kullanılmaz.
- **Nasıl çalışır?** (`.steps`): üç adım.
- **Kimler için?** (`.audience`): dört meslek kartı.
- **Erken erişim** (`.signup`, `id="erken-erisim"`): kayıt formu (e-posta zorunlu; meslek ve randevuları şu an nasıl yönettiği seçmeli).
- **Alt bilgi** (`.footer`).

Kullanıcıyla Türkçe konuşulur. Sitedeki tüm yazılar da Türkçedir. Sayfaya henüz verilemeyecek sözler (ücretsiz kullanım, tarih vb.) yazılmaz.

## Teknoloji

- **HTML, CSS ve JavaScript.** Başka hiçbir dil ya da araç yok.
- Yazı tipleri Google Fonts'tan geliyor: başlıklarda Fraunces, metinlerde Inter.
- Dosyalar:
  - `index.html`: sayfanın içeriği.
  - `styles.css`: tüm stiller. Renkler en üstteki `:root` bölümünde tanımlı; renk değiştirmek gerekirse oradan değiştirilir. Butonlar ortak `.button` sınıfını kullanır.
  - `signup-form.js`: erken erişim formunu sayfadan ayrılmadan gönderir, sonucu formun altında (`.signup__status`) ya da form yerine teşekkür mesajıyla gösterir. Fonksiyonlarını test için `window.RitmaSignup` altında açar.
  - `tests/signup-form.test.html`: `signup-form.js` testleri.
  - `docs/superpowers/`: tasarım belgesi ve uygulama planı.

## Komutlar

Kurulum veya derleme yok.

- Sayfayı görmek için `index.html` tarayıcıda açılır.
- Testler için `tests/signup-form.test.html` tarayıcıda açılır; en altta "N/N geçti" yazar. Başsız çalıştırmak için: `msedge --headless=new --disable-gpu --virtual-time-budget=5000 --dump-dom <dosya yolu>` ve çıktıda `id="summary"` aranır.

## Kurallar

- **Dosya ve klasör adları İngilizce olur** (ör. `signup-form.js`, `images/`). Sitedeki yazılar ise Türkçe kalır.
- CSS sınıf adları mevcut düzene uyar: `bolum__parca` biçiminde, İngilizce (ör. `hero__title`, `signup__form`).
- Yeni renkler doğrudan yazılmaz; `:root` içine değişken olarak eklenir.
- Sayfa mobilde de düzgün görünmeli ve klavyeyle kullanılabilmeli.
- Kayıt sayfa içi formla alınır. Form servisi henüz seçilmedi. Seçilince `index.html` içindeki `.signup__form` öğesinin `action` değerine servisin `https://` adresi yazılır. Adres boşken form gönderilirse "Kayıt henüz açık değil" mesajı gösterilir.

## Git

- Kullanıcı açıkça onay vermeden hiçbir branch üzerinde commit, push, merge yapılmaz ve PR açılmaz. Onay her işlem için ayrı alınır; bir kez verilen onay sonrakileri kapsamaz.
- Bu kural Superpowers planları ve becerileri (writing-plans, executing-plans, subagent-driven-development, finishing-a-development-branch vb.) için de geçerlidir. Planda "Commit" adımı olsa bile kullanıcıya sorulmadan commit atılmaz.

## Yasaklar

- HTML, CSS ve JavaScript dışında bir şey kullanılmaz: React, Vue, Tailwind, Bootstrap, jQuery, TypeScript, Sass gibi kütüphane, çerçeve veya dil eklenmez.
- npm, `package.json`, derleme araçları (Vite, Webpack vb.) eklenmez.
- Türkçe dosya adı kullanılmaz.
