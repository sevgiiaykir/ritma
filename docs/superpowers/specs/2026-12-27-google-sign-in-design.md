# Google ile giriş: tasarım

Tarih: 2026-12-27. Durum: kullanıcı onayladı.

## Amaç

Sağlayıcılar Ritma paneline Google hesaplarıyla kayıt olup giriş yapabilsin. E-posta ve parola yöntemi aynen çalışmaya devam etsin. (Özellik, `2026-11-29-backend-and-panel-design.md` içinde sonraya bırakılmıştı.)

## Kullanıcının kararları

- Aynı e-postayla parolalı bir hesap varsa mevcut parola bir kez sorulur ve hesaplar bağlanır; sonraki girişlerde Google yeter.
- "Google ile devam et" butonu giriş ve kayıt sayfasında bulunur.
- Hesabı olmayan kişiye hesap hemen açılır; ad ve e-posta Google'dan alınır, parola istenmez.
- Google'dan yalnızca kimlik bilgisi istenir (`openid email profile`).
- Yeni NuGet paketi eklenmez.

## Kapsam dışı

- Google Takvim, danışan sayfaları.
- Google bağlantısını kaldırma, Google ile açılan hesaba sonradan parola ekleme.
- "Parolamı unuttum". Bilinen sınır: parolasını unutan kişi mevcut hesabını bağlayamaz.
- Canlıya alma: Google Cloud'da canlı adres ve Azure ayarları ayrı bir adımdır.

## Yaklaşımlar

| Yol | Değerlendirme |
|---|---|
| **A. Tam sayfa yönlendirme, dönüş frontend sayfasına (seçilen)** | Dönüş sayfası kodu JSON POST ile API'ye verir. Proxy'nin başlık listesi ve JSON kuralı değişmez, sayfada dış betik çalışmaz. |
| B. Google'ın hazır butonu | Dış betik gerekir. Kimlik belgesi tarayıcıdan geldiği için imza doğrulaması elle yazılır. |
| C. ASP.NET Core `AddOAuth` | Yönlendirme yanıtları API'den gelir; proxy'nin `Location` iletmesi gerekir. |

## Akış

1. Sayfa `GET /api/auth/google` ile özelliğin açık olup olmadığını sorar: `{ enabled }`. Kapalıysa buton görünmez.
2. Buton `POST /api/auth/google/start` çağırır. API rastgele `state`, `nonce` ve PKCE `code_verifier` üretir, bunları şifreli ve 10 dakikalık bir çerezde saklar, Google adresini `{ url }` olarak döner. Sayfa bu adrese gider.
3. Google, `{Frontend:BaseUrl}/app/google.html?code=…&state=…` adresine döner. Sayfa parametreleri okur, adres çubuğundan siler ve `POST /api/auth/google/callback` (`code`, `state`) çağırır.
4. API çerezi her durumda siler, `state` değerini karşılaştırır, kodu Google'da kimlik belgesine (`id_token`) çevirir ve belgeyi denetler.
5. Sonuç:

| Durum | Yanıt |
|---|---|
| Google numarası bir hesaba bağlı | Oturum açılır, `{ status: "signedIn" }` |
| E-posta kayıtlı değil | Hesap açılır, oturum açılır, `{ status: "signedIn" }` |
| E-posta başka bir hesapta | Bağlama bilgisi şifreli, 10 dakikalık ikinci bir çereze yazılır, `{ status: "passwordRequired", email }` |

6. Parola ekranı `POST /api/auth/google/link` (`password`) çağırır. Parola doğruysa Google numarası hesaba yazılır ve oturum açılır.

E-posta, Google numarası başka olan bir hesapta kayıtlıysa bağlama yapılmaz, 409 döner.

## Güvenlik kuralları

- Bağlı hesap yalnızca Google'ın `sub` değeriyle bulunur, e-postayla değil.
- Kimlik belgesinde `iss`, `aud`, `exp`, `nonce` ve `email_verified` denetlenir. Belge tarayıcıdan değil doğrudan Google'dan TLS ile alındığı için imza ayrıca doğrulanmaz (OpenID Connect Core 3.1.3.7, madde 6).
- `start`, `callback` ve `link` ortak istek sınırına (`RateLimits.Strict`) tabidir.
- İki çerez `HttpOnly`, `SameSite=Lax`, Production'da `Secure` olur ve Data Protection ile, birbirinden ayrı amaçlarla şifrelenir.
- Dönüş adresi istekten değil `Frontend:BaseUrl` ayarından üretilir.
- Kod, belge, e-posta, gizli anahtar ve Google'ın yanıt gövdesi loglanmaz; yalnızca sabit bir neden yazılır.
- Parolası olmayan hesaba parolayla girilemez; yanıt yanlış parola ile aynıdır.

## Veri

`004_google_sign_in.sql`: `providers.google_subject text` (boş olabilir, tekil) eklenir, `password_hash` boş olabilir hâle gelir, ikisinden en az biri dolu olmalıdır. Mevcut satırlar değişmez.

## Ayarlar

`Google:ClientId` ve `Google:ClientSecret`. İkisi de yoksa özellik kapalıdır ve uygulama eskisi gibi çalışır. Yalnızca biri verilmişse API, eksik ayarı söyleyen bir hatayla başlamaz. Değerleri yalnızca kullanıcı girer; `backend/.env.example` örnek değer içerir.

## Hatalar

Kullanıcı vazgeçerse, süre dolarsa, `state` tutmazsa ya da Google'a ulaşılamazsa dönüş sayfası Türkçe bir açıklama ve giriş sayfası bağlantısı gösterir. Google'a ulaşılamaması 502, geçersiz deneme 400 döner.

## Bittiğinin ölçütü

- Yukarıdaki durumlar ve güvenlik kuralları sahte bir Google sunucusuyla otomatik testlerden geçer; her güvenlik kuralı geçici olarak bozulup testin düştüğü görülür.
- Mevcut testler geçmeye devam eder.
- Kullanıcı gerçek Google hesabıyla yerelde (`http://localhost:5030`) giriş yapar.

## Uygulayana bırakılanlar

Sınıf adları, butonun ayrıntılı görünümü (mevcut `.button` düzenine uyar) ve metinlerin son hâli.
