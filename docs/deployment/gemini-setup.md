# Yazarak randevu için Gemini kurulumu

Ritma'nın "Ayşe'yi yarın 15.00'e al" cümlesini anlayabilmesi için Google'dan ücretsiz bir anahtar alman gerekir. Bilgiler 2026-12-28'de Google belgelerinden kontrol edildi; ekran adları değişebilir.

Özelliğin nasıl çalıştığı: `docs/superpowers/specs/2026-12-28-text-appointment-design.md`. Sırayla 1, 2 ve 3. bölümü uygula.

## İki kural

1. **Anahtar paroladır.** Sohbete, belgeye ya da depoya yazılmaz.
2. **Gerçek danışan bilgisi yazılmaz.** Ücretsiz katmanda yazdıklarını Google ürünlerini geliştirmekte kullanabilir ve çalışanları okuyabilir. Denemelerde uydurma isim kullan.

## 1. Anahtarı al

1. [aistudio.google.com/apikey](https://aistudio.google.com/apikey) adresini aç, kişisel Google hesabınla gir ve koşulları kabul et.
2. **Create API key**'e bas. Proje sorulursa **yeni bir proje** oluştur (ör. `Ritma AI`); Google ile giriş için açtığın projeyi seçme.
3. Telefonla doğrulama istenirse ekrandaki QR kodu telefonunla okut.
4. Anahtarı kopyalayıp parola yöneticin gibi güvenli bir yerde sakla.
5. Projenin yanında ücretsiz katmanda olduğunun yazdığını kontrol et.
6. Sınırlar sayfasında **Gemini 3.5 Flash-Lite** için dakikalık ve günlük istek sayılarını not al. Bu sayılar gizli değildir, Claude'a yazabilirsin.

**Ücret ödememek için:** "Set up billing", "Upgrade" gibi butonlara basma ve kart bilgisi girme. "Free tier unavailable" yazarsa ödeme yöntemi ekleme, Claude'a söyle.

## 2. Kendi bilgisayarında dene

1. API'nin gizli değer dosyasında bu iki satır varsa doldur, yoksa ekle (tırnaksız):

   ```
   Gemini__ApiKey=…
   Gemini__AllowedEmails=demo@ritma.local
   ```

2. İki sunucuyu yeniden başlat, `http://localhost:5030` adresinde demo hesabıyla gir.
3. **Randevular** sekmesindeki kutuya `Ayşe'yi yarın 15.00'e al` yaz ve **Hazırla**'ya bas. Form, demo müşterisi Ayşe Demir, yarının tarihi ve 15:00 ile açılmalı. Kayıtlı olmayan bir isim yazarsan "müşteri bulunamadı" uyarısı çıkar; bu hata değildir.

**API başlamazsa:** Anahtar yazılıp `Gemini__AllowedEmails` boş bırakılmıştır ya da anahtarın içinde boşluk kalmıştır. Hata mesajı hangi ayarın sorunlu olduğunu söyler.

**Bilmen gereken sınırlar:** Hesap başına günde 50 cümle yazılabilir. Google'ın kendi sınırı daha önce dolarsa Ritma bunu söyler; randevuyu her zaman formdan ekleyebilirsin.

## 3. Canlıda dene (merge'ten sonra)

1. Canlı sitede yalnızca deneme için kullanacağın hesabı **önce Ritma'da aç**. Ayarı ondan sonra yap: Ritma kayıtta e-postayı doğrulamadığı için, henüz hesabı olmayan bir e-postayı yazarsan başkası o adresle hesap açıp özelliği kullanabilir.
2. Azure'da `ritma-api` → **Settings → Environment variables** bölümüne iki ayarı ekle, sonra bir kez **Apply**'a bas:
   - `Gemini__ApiKey`: anahtarın
   - `Gemini__AllowedEmails`: test hesabının e-postası
3. O hesapla gir: kutu görünmeli. Yeni hesapta müşteri olmadığı için önce **Müşteriler** sekmesinden uydurma bir müşteri ekle, sonra onun adıyla dene.
4. Başka bir hesapla gir: kutu görünmemeli.

## Kapatmak

- **Özelliği kapatmak:** Azure'daki iki `Gemini__` ayarını birlikte sil. Normal randevu ekleme çalışmaya devam eder.
- **Anahtar başkasının eline geçtiyse:** AI Studio'daki anahtar listesinden sil ve yenisini oluştur. Yeni anahtarı hem Azure'daki `Gemini__ApiKey` ayarına hem kendi gizli değer dosyana yaz.
- **Yanlışlıkla faturalandırma açıldıysa:** Projenin faturalandırma hesabıyla bağlantısını kaldır; proje ücretsiz katmana döner.

## Kaynaklar

- [API anahtarı](https://aistudio.google.com/docs/api-key), [Doğrulama](https://aistudio.google.com/docs/verification), [Faturalandırma](https://aistudio.google.com/docs/billing)
- [Sınırlar](https://aistudio.google.com/docs/rate-limits), [Koşullar](https://aistudio.google.com/docs/terms)
