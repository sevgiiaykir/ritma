# Google ile girişi kurma

"Google ile devam et" butonunun çalışması için Google Cloud'da ücretsiz bir uygulama kaydı gerekir. Kayıttan alınan iki değer API'ye girilene kadar buton görünmez ve uygulama eskisi gibi çalışır.

Bilgiler 2026-12-27'de Google belgelerinden kontrol edildi (kaynaklar en altta). Ekran adları zamanla değişebilir.

**İstemci gizli anahtarı (client secret) paroladır:** yalnızca aşağıda söylenen yere yazılır; sohbete, belgeye ya da depoya yazılmaz.

## 1. Google Cloud kaydı

1. [console.cloud.google.com](https://console.cloud.google.com) adresinde Google hesabınla giriş yap ve yeni bir proje oluştur (ör. `Ritma`).
2. Menüden **Google Auth Platform** sayfasını aç. İlk kurulumda uygulama adı (`Ritma`), destek e-postası ve kitle sorulur; kitle olarak **External** seç.
3. **Clients** bölümünde **Create Client** ile yeni bir istemci oluştur, tür olarak **Web application** seç.
4. **Authorized redirect URIs** altına şu adresi birebir ekle:

   ```
   http://localhost:5030/app/google.html
   ```

   **Authorized JavaScript origins** boş kalır.
5. Oluşan **Client ID** ve **Client secret** değerlerini kopyala.

Ritma yalnızca kimlik, e-posta ve ad ister (`openid email profile`). Google, yalnızca bu izinleri isteyen uygulamalarda test aşamasında da herkesin girebildiğini, test kullanıcısı listesinin gerekmediğini yazıyor. Ritma'da henüz denenmedi; giriş engellenirse **Audience** bölümünde kendi adresini test kullanıcısı olarak ekle.

## 2. Kendi bilgisayarında deneme

1. API'nin gizli değer dosyasına (veritabanı bağlantısının durduğu dosya; şablonda da örneği var) iki satır ekle:

   ```
   Google__ClientId=…
   Google__ClientSecret=…
   ```

2. İki sunucuyu yeniden başlat ve `http://localhost:5030/app/login.html` adresini aç.

API ilk açılışta `004_google_sign_in` betiğini geliştirme veritabanına uygular: hesaplara boş bir alan eklenir, mevcut kayıtlar değişmez.

**Denenecekler:**

- [ ] Ritma'da hesabı olmayan bir Google hesabı: panel açılır, Ayarlar'da rezervasyon linki vardır.
- [ ] Çıkış yapıp aynı Google hesabıyla yeniden giriş: aynı hesap açılır.
- [ ] E-postası Ritma'da parolayla kayıtlı bir Google hesabı: parola bir kez sorulur, sonraki girişte sorulmaz.
- [ ] Google sayfasında vazgeçmek: Türkçe açıklama ve giriş sayfası bağlantısı çıkar.

## 3. Canlıya alma (ayrı adım)

1. Google'daki aynı istemciye ikinci dönüş adresini ekle: canlı frontend adresi + `/app/google.html`. Adres, API'deki `Frontend__BaseUrl` ayarıyla aynı alan adını kullanmalıdır.
2. Azure'da **API** uygulamasına (`ritma-api`) `Google__ClientId` ve `Google__ClientSecret` ayarlarını tırnaksız gir. Yalnızca biri girilirse API başlamaz.
3. **Audience** bölümünde uygulamayı yayına al (**Publish app**). Google, marka doğrulaması yapılmadan uygulama adını ve logosunu izin ekranında göstermeyebilir.

Kod `main`'e girince `004_google_sign_in` betiği canlı veritabanına da uygulanır; ayarlar girilene kadar buton canlıda görünmez.

## Sorun çıkarsa

| Belirti | Neden |
|---|---|
| Buton görünmüyor | İki ayar girilmemiş ya da API yeniden başlatılmamış |
| API başlamıyor, hatada `'Google:ClientId' ayarı eksik` ya da `'Google:ClientSecret' ayarı eksik` yazıyor | Ayarlardan yalnızca biri girilmiş |
| Google "redirect_uri_mismatch" diyor | Dönüş adresi kayıttakiyle birebir aynı değil |
| "Google ile giriş tamamlanamadı" | 10 dakika geçti, sayfa ikinci kez kullanıldı ya da gizli anahtar yanlış; `Ritma.Google` loguna bakılır |

## Bilinen sınırlar

- "Parolamı unuttum" özelliği yok; parolasını unutan kişi mevcut hesabını Google'a bağlayamaz.
- Google bağlantısı panelden kaldırılamaz, Google ile açılan hesaba sonradan parola eklenemez.
- Aynı tarayıcıda iki sekmeden aynı anda Google girişi başlatılırsa ikisi de tamamlanmayabilir; yeniden denemek yeterlidir.
- **Eski sürüme dönmek:** Google ile hesap açıldıktan sonra API bu özellikten önceki sürüme döndürülürse o hesapların paneli ve rezervasyon sayfası hata verir, çünkü eski sürüm parolasız hesabı okuyamaz. Özelliği kapatmak için sürümü geri almak yerine iki Google ayarı silinir.
- Google girişi ortak istek sınırından iki, parola da sorulursa üç istek harcar. Canlıda sınır bütün kullanıcılar için ortak ve dakikada 10'dur.

## Kaynaklar

- [OpenID Connect](https://developers.google.com/identity/openid-connect/openid-connect)
- [Using OAuth 2.0 for Web Server Applications](https://developers.google.com/identity/protocols/oauth2/web-server)
- [Manage App Audience](https://support.google.com/cloud/answer/15549945)
