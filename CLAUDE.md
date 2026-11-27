# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Proje Özeti

Ritma; danışman, koç, eğitmen, diyetisyen gibi serbest çalışan hizmet sağlayıcılar için bir randevu ve müşteri takip sistemi olacak. Ürünün kendisi henüz yok. Şu an projede sadece tanıtım sayfası (landing page) var, o da yalnızca en üstteki hero bölümünden oluşuyor:

- Üst satır: hedef kitle ("Danışmanlar, koçlar, eğitmenler ve diyetisyenler için")
- Başlık: "Ritma"
- Tek cümlelik slogan
- "Erken erişim için kaydol" butonu

Kullanıcıyla Türkçe konuşulur. Sitedeki tüm yazılar da Türkçedir.

## Teknoloji

- **HTML, CSS ve JavaScript.** Başka hiçbir dil ya da araç yok.
- Yazı tipleri Google Fonts'tan geliyor: başlıklarda Fraunces, metinlerde Inter.
- Dosyalar:
  - `index.html`: sayfanın içeriği.
  - `styles.css`: tüm stiller. Renkler en üstteki `:root` bölümünde tanımlı; renk değiştirmek gerekirse oradan değiştirilir.
  - JavaScript gerekirse ayrı bir `.js` dosyasına yazılır ve `index.html` içinden bağlanır.

## Komutlar

Kurulum, derleme veya test komutu yok. Sayfayı görmek için `index.html` dosyası tarayıcıda açılır.

## Kurallar

- **Dosya ve klasör adları İngilizce olur** (ör. `signup-form.js`, `images/`). Sitedeki yazılar ise Türkçe kalır.
- CSS sınıf adları mevcut düzene uyar: `bolum__parca` biçiminde, İngilizce (ör. `hero__title`, `hero__cta`).
- Yeni renkler doğrudan yazılmaz; `:root` içine değişken olarak eklenir.
- Sayfa mobilde de düzgün görünmeli ve klavyeyle kullanılabilmeli.
- Erken erişim butonu şu an `#erken-erisim` adresine gidiyor ama sayfada böyle bir bölüm henüz yok. Kaydın nasıl alınacağına (sayfada form, e-posta, harici form) henüz karar verilmedi; seçmeden önce kullanıcıya sorulmalı.

## Yasaklar

- HTML, CSS ve JavaScript dışında bir şey kullanılmaz: React, Vue, Tailwind, Bootstrap, jQuery, TypeScript, Sass gibi kütüphane, çerçeve veya dil eklenmez.
- npm, `package.json`, derleme araçları (Vite, Webpack vb.) eklenmez.
- Türkçe dosya adı kullanılmaz.
