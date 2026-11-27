# Tanıtım Sayfasının Devamı: Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Hero'nun altına "Tanıdık geldi mi?", "Nasıl çalışır", "Kimler için", "Erken erişim" (form) ve alt bilgi bölümlerini eklemek. Erken erişim formu, servis adresi girilene kadar ziyaretçiye "kayıt henüz açık değil" mesajı gösterecek.

**Architecture:** Statik `index.html` + `styles.css`. Form davranışı ayrı bir `signup-form.js` dosyasında. Bu dosya, test edilebilsin diye fonksiyonlarını `window.RitmaSignup` altında dışa açar. Testler için `tests/signup-form.test.html` var. Bu sayfa tarayıcıda açılır, sahte bir `fetch` ile çalışır ve sonuçları ekrana yazar.

**Tech Stack:** Yalnızca HTML, CSS, JavaScript. Fontlar Google Fonts'tan geliyor: Fraunces ve Inter.

**Spec:** `docs/superpowers/specs/2026-11-28-landing-sections-design.md`

## Global Constraints

- Yalnızca HTML, CSS ve JS kullanılır. Kütüphane, çerçeve, npm, `package.json` veya derleme aracı eklenmez.
- Dosya ve klasör adları İngilizce olur. Sayfadaki tüm metinler Türkçedir.
- CSS sınıf adları `bolum__parca` biçiminde ve İngilizce yazılır (ör. `problem__title`, `signup__form`).
- Yeni renkler doğrudan yazılmaz. Önce `:root` içine değişken olarak eklenir, sonra değişken üzerinden kullanılır.
- Sayfa mobilde (360px genişlik) düzgün görünür ve klavyeyle baştan sona kullanılabilir. Tüm etkileşimli öğelerde `:focus-visible` görünür.
- Sayfada tek bir `<main>` bulunur ve hero onun içinde bir `<section>` olur.
- WhatsApp logosu, adı veya marka görseli kullanılmaz. Yazışma yalnızca baloncuk görünümünde olur.

## Review Focus

1. **Çift gönderim:** Kullanıcı "Kaydol" düğmesine art arda basarsa yalnızca bir istek gitmeli. Gönderim sürerken düğme devre dışı kalır. Bunu Task 3'teki `test_double_submit_sends_once` testi kontrol eder.
2. **Ağ hatası:** `fetch` hata fırlatırsa (çevrimdışı olma gibi) sayfa çökmemeli. Hata mesajı görünmeli, form yerinde kalmalı ve düğme yeniden etkinleşmeli. Bunu Task 3'teki `test_network_failure_shows_error` testi kontrol eder.
3. **Servisin 2xx dışı yanıtı:** Servis 4xx veya 5xx dönerse kullanıcı başarı mesajı görmemeli, hata mesajı görmeli. Bunu Task 3'teki `test_non_ok_response_shows_error` testi kontrol eder.
4. **Servis adresi henüz yok:** Form gönderilirse hiçbir istek atılmamalı ve "Kayıt henüz açık değil" mesajı görünmeli. Bunu Task 3'teki `test_unconfigured_does_not_fetch` testi kontrol eder.
5. **Mobilde taşma ve klavye:** 360px genişlikte yatay kaydırma çubuğu çıkmamalı. Sekme (Tab) tuşu sırası hero düğmesi → e-posta → meslek → yönetim şekli → Kaydol olmalı. Bunu Task 1'deki 5. adım ve Task 2'deki 4. adım elle kontrol eder.

---

### Task 1: Bölüm iskeleti ve içerik bölümleri (sorun, adımlar, kitle, alt bilgi)

**Files:**
- Modify: `index.html` (`<main class="hero">` yerine `<main>` gelecek ve içine `<section class="hero">` ile yeni bölümler girecek)
- Modify: `styles.css` (`:root` içine yeni değişkenler, yeni bölüm stilleri)

**Interfaces:**
- Produces: `<section class="signup" id="erken-erisim">` bölümü için yer. Bölüm Task 2'de doldurulacak, bu görevde yalnızca başlık ve kısa açıklama içeren boş bir kabuk olacak. Ayrıca `:root` değişkenleri: `--surface-alt: #f2ede4`, `--line: #e2ddd3`, `--bubble-in: #ffffff`, `--bubble-out: #dff0e6`.
- Hero'nun kendi stilleri (`.hero`, `.hero__*`) değişmeyecek. `html, body { height: 100% }` kuralı kaldırılacak, çünkü artık sayfa kayıyor ve hero yüksekliği zaten `min-height: 100vh` ile sağlanıyor.

- [ ] **Step 1: Mevcut durumu ilk commit olarak kaydet**

```bash
git add CLAUDE.md index.html styles.css docs/
git commit -m "chore: mevcut hero sayfası ve tasarım belgesi"
```

- [ ] **Step 2: `index.html` yapısını kur**

Sıralama `main > section.hero, section.problem, section.steps, section.audience, section.signup#erken-erisim` şeklinde olacak, ardından `main` dışında `footer.footer` gelecek. Her bölümde bir `<h2>` başlığı olacak ve `aria-labelledby` ile bölüme bağlanacak. Metinler şöyle:

- **problem:** Başlık "Tanıdık geldi mi?". Baloncuklar sırasıyla: gelen "Hocam yarın 3 boş mu? 🙏", giden "3 dolu, 5 olur mu?", gelen "Tamam 5 😊", gelen "Çok özür dilerim, bugün gelemiyorum 😔", giden "Seansımız 15:00'teydi, yolda mısınız?". Altta: "Randevu pazarlığı, son dakika iptalleri, unutulan seanslar… Hepsi mesaj kutunuzda kayboluyor." Baloncuk listesi `<ol class="problem__chat">` olacak ve her baloncuk `<li class="problem__bubble problem__bubble--in|--out">` olacak.
- **steps:** Başlık "Nasıl çalışır?". `<ol class="steps__list">` içinde 3 madde: "Uygun saatlerini gir" / "Haftalık çalışma saatlerini bir kez belirle, Ritma boşlukları kendisi göstersin.", "Linkini paylaş" / "Danışanların sana yazmadan, kendilerine uyan saati seçsin.", "Hatırlatmayı Ritma'ya bırak" / "Seanstan önce danışanına hatırlatma gitsin, iptaller önceden gelsin."
- **audience:** Başlık "Kimler için?". 4 kart: Diyetisyenler ("Haftalık kontrolleri ve takip görüşmelerini tek takvimde topla."), Koçlar ("Seans paketlerini ve danışan notlarını kaybetmeden yönet."), Eğitmenler ("Birebir ve grup derslerinin saatlerini kolayca paylaş."), Danışmanlar ("Görüşme taleplerini e-posta trafiğine boğulmadan al.").
- **signup (kabuk):** Başlık "Listeye ilk sen gir", açıklama "Ritma hazır olduğunda ilk sen haber al." Henüz verilemeyecek bir söz (ücretsiz kullanım gibi) yazılmayacak.
- **footer:** "© 2026 Ritma"

- [ ] **Step 3: `styles.css` içine bölüm stillerini ekle**

Bölümlerde `padding: clamp(4rem, 10vw, 7rem) 1.5rem` olacak ve içerik `max-width: 60rem` ile ortalanacak. `problem` ve `audience` zemininde `var(--surface-alt)` kullanılacak. `h2` başlıklarında Fraunces fontu ve `clamp(2rem, 5vw, 2.75rem)` boyutu olacak. Baloncukların genişliği `max-width: 80%` olacak, gelenler sola, gidenler sağa yaslanacak ve sırasıyla `--bubble-in` ile `--bubble-out` zemin rengini alacak. Yazışma kutusu `max-width: 24rem` olacak. Adımlar ve kartlar grid ile dizilecek: `grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr))`. Böylece mobilde kendiliğinden alt alta geçecekler. Adım numaraları CSS sayacıyla (`counter`) Fraunces fontunda ve `var(--accent)` renginde gösterilecek.

- [ ] **Step 4: Tarayıcıda doğrula**

`index.html` dosyasını aç. Beklenen: hero eskisi gibi tam ekran görünüyor. Aşağı kaydırınca sırasıyla dört bölüm ve alt bilgi geliyor. Hero düğmesine tıklayınca sayfa "Listeye ilk sen gir" bölümüne iniyor. Geliştirici araçlarının Console sekmesinde hata yok.

- [ ] **Step 5: Mobil ve klavye kontrolü**

Geliştirici araçlarında genişliği 360px'e ayarla. Beklenen: yatay kaydırma çubuğu yok, adımlar ve kartlar tek sütunda, baloncuklar taşmıyor. Tab tuşuna bas. Beklenen: hero düğmesine odaklanılıyor ve odak çerçevesi görünüyor.

- [ ] **Step 6: Commit**

```bash
git add index.html styles.css
git commit -m "feat: sorun, nasıl çalışır, kimler için bölümleri ve alt bilgi"
```

---

### Task 2: Erken erişim formu (HTML + CSS)

**Files:**
- Modify: `index.html` (`section.signup` içi)
- Modify: `styles.css`

**Interfaces:**
- Consumes: Task 1'deki `section.signup#erken-erisim` kabuğu ve `:root` değişkenleri.
- Produces: Task 3'ün JS'inin dayandığı işaretleme:
  - `<form class="signup__form" action="" method="POST">`. Formun hemen üstünde şu yorum satırı bulunur: `<!-- Form servisi seçilince adresini action içine yaz, ör. action="https://formspree.io/f/xxxxxxx" -->`
  - Alanlar: `input#signup-email[name="email"][type="email"][required][autocomplete="email"]`, `select#signup-profession[name="profession"]`, `select#signup-current-tool[name="current_tool"]`. Her alanın görünür bir `<label for>` etiketi olacak.
  - Düğme: `button.signup__submit[type="submit"]` ve metni "Kaydol".
  - Durum alanı: `<p class="signup__status" role="status" aria-live="polite"></p>`. Formun içinde, düğmenin altında yer alır.
- `profession` seçenekleri: boş değerli "Seçmek istemiyorum" (varsayılan), "Diyetisyen", "Koç", "Eğitmen", "Danışman", "Diğer". `value` değerleri Türkçe metnin kendisi olacak, böylece kayıtlar okunur kalır.
- `current_tool` seçenekleri: boş değerli "Seçmek istemiyorum" (varsayılan), "WhatsApp veya telefon", "Kâğıt ajanda", "Bir uygulama", "Diğer".
- Etiket metinleri: "E-posta adresin", "Mesleğin", "Randevularını şu an nasıl yönetiyorsun?"
- Yeni renk değişkeni: `--danger: #a23b2a`. Bu renk Task 3'teki hata mesajı (`.signup__status--error`) için kullanılacak.

- [ ] **Step 1: Formu yukarıdaki işaretlemeyle yaz**

- [ ] **Step 2: Stil ver**

Etiketler alanların üstünde olacak. Alanlar `width: 100%` ve `min-height: 3rem` olacak, `border: 1px solid var(--line)` ile çerçevelenecek ve `border-radius: 0.75rem` alacak. Odaklanınca `outline: 3px solid var(--accent)` görünecek. Form `max-width: 28rem` ile ortalanacak. "Kaydol" düğmesi `.hero__cta` ile aynı görünecek: bu stiller ortak bir seçiciye taşınacak, kod kopyalanmayacak. Düğmenin `:disabled` hali `opacity: 0.6` ve `cursor: progress` olacak. `.signup__status--error` için `color: var(--danger)` tanımlanacak. `.signup__success` sınıfında Fraunces fontu ve `1.5rem` boyut olacak.

- [ ] **Step 3: Tarayıcıda doğrula**

E-postayı boş bırakıp "Kaydol"a bas. Beklenen: tarayıcı "bu alanı doldurun" uyarısını gösteriyor. Sonra "abc" yazıp gönder. Beklenen: geçersiz e-posta uyarısı çıkıyor.

- [ ] **Step 4: Klavye ve mobil kontrolü**

Tab ile ilerle. Beklenen sıra: hero düğmesi → e-posta → meslek → yönetim şekli → Kaydol, ve her birinde odak çerçevesi görünüyor. 360px genişlikte form taşmıyor.

- [ ] **Step 5: Commit**

```bash
git add index.html styles.css
git commit -m "feat: erken erişim formu"
```

---

### Task 3: `signup-form.js` ve testleri

**Files:**
- Create: `signup-form.js`
- Create: `tests/signup-form.test.html`
- Modify: `index.html` (`</body>` öncesine `<script src="signup-form.js" defer></script>`)

**Interfaces:**
- Consumes: Task 2'deki form işaretlemesi (`.signup__form`, `.signup__submit`, `.signup__status`).
- Produces (`window.RitmaSignup`):
  - `isEndpointConfigured(action: string | null): boolean`: Adres `https://` ile başlıyorsa `true`, aksi halde `false` döner.
  - `submitSignup(form: HTMLFormElement, fetchFn: typeof fetch): Promise<"success" | "not-configured" | "error">`. Adres ayarlı değilse `fetchFn` hiç çağrılmaz. Ayarlıysa `fetchFn(action, { method: "POST", body: new FormData(form), headers: { Accept: "application/json" } })` çağrılır. `response.ok` ise `"success"` döner. Yanıt ok değilse ya da istek hata fırlatırsa `"error"` döner.
  - `initSignupForm(form: HTMLFormElement, fetchFn = window.fetch.bind(window)): void`: `submit` olayında `preventDefault` çağırır. Gönderim sürüyorsa yeni bir gönderimi yok sayar. Göndermeden önce düğmeyi devre dışı bırakır ve durum alanına "Gönderiliyor…" yazar. Sonuca göre:
    - `"success"`: Formu, `<p class="signup__success" tabindex="-1">` ile değiştirir ve odağı bu paragrafa taşır.
    - `"not-configured"` / `"error"`: Durum alanına ilgili mesajı yazar, alana `signup__status--error` sınıfını ekler ve düğmeyi yeniden etkinleştirir.
  - Sayfa yüklenince `document.querySelector(".signup__form")` bulunursa `initSignupForm` çağrılır.
- Mesajların tam metni şöyle (sabit olarak dosyanın en üstünde tanımlanacak):
  - Başarı: "Teşekkürler, listedesin! Ritma hazır olduğunda ilk sana haber vereceğiz."
  - Adres yok: "Kayıt henüz açık değil. Çok yakında burada olacak."
  - Hata: "Bir sorun oldu, kaydın alınamadı. Lütfen biraz sonra tekrar dene."
- Kod bir IIFE içinde yazılacak ve yalnızca `window.RitmaSignup` nesnesini dışa açacak. Modül sistemi kullanılmayacak, çünkü dosya `file://` üzerinden de çalışmalı.

- [ ] **Step 1: Test sayfasını yaz (`tests/signup-form.test.html`)**

Sayfa `../signup-form.js` dosyasını yükler. Her test, Task 2'deki alanlarla bir `<form>` kurar. Yardımcı `test(name, asyncFn)` fonksiyonu her sonucu listeye "✓ ad" ya da "✗ ad: hata" olarak yazar ve en altta "N/N geçti" özetini gösterir. Sahte fetch, çağrıları sayar ve istenen yanıtı ya da hatayı döndürür. Testler:

```js
test("isEndpointConfigured", () => {
  assert(RitmaSignup.isEndpointConfigured("https://formspree.io/f/abc") === true);
  assert(RitmaSignup.isEndpointConfigured("") === false);
  assert(RitmaSignup.isEndpointConfigured(null) === false);
  assert(RitmaSignup.isEndpointConfigured("#erken-erisim") === false);
});
test("test_unconfigured_does_not_fetch", async () => {
  const f = fakeFetch({ ok: true }); const form = makeForm("");
  assert(await RitmaSignup.submitSignup(form, f) === "not-configured");
  assert(f.calls.length === 0);
});
test("success posts FormData to action", async () => {
  const f = fakeFetch({ ok: true }); const form = makeForm("https://example.test/f");
  form.email.value = "a@b.co";
  assert(await RitmaSignup.submitSignup(form, f) === "success");
  assert(f.calls[0].url === "https://example.test/f");
  assert(f.calls[0].init.method === "POST");
  assert(f.calls[0].init.body.get("email") === "a@b.co");
});
test("test_non_ok_response_shows_error", async () => {
  assert(await RitmaSignup.submitSignup(makeForm("https://example.test/f"), fakeFetch({ ok: false })) === "error");
});
test("test_network_failure_shows_error", async () => {
  const form = makeForm("https://example.test/f"); const f = fakeFetch(new TypeError("offline"));
  RitmaSignup.initSignupForm(form, f);
  form.requestSubmit(); await settle();
  assert(form.querySelector(".signup__status").textContent === "Bir sorun oldu, kaydın alınamadı. Lütfen biraz sonra tekrar dene.");
  assert(form.querySelector(".signup__status").classList.contains("signup__status--error"));
  assert(form.querySelector(".signup__submit").disabled === false);
});
test("test_double_submit_sends_once", async () => {
  const form = makeForm("https://example.test/f"); const f = fakeFetch({ ok: true }, { delayMs: 50 });
  RitmaSignup.initSignupForm(form, f);
  form.requestSubmit(); form.requestSubmit(); await settle(100);
  assert(f.calls.length === 1);
});
test("success replaces form with message", async () => {
  const wrap = document.createElement("div"); const form = makeForm("https://example.test/f"); wrap.append(form);
  RitmaSignup.initSignupForm(form, fakeFetch({ ok: true }));
  form.requestSubmit(); await settle();
  assert(wrap.querySelector(".signup__form") === null);
  assert(wrap.querySelector(".signup__success").textContent === "Teşekkürler, listedesin! Ritma hazır olduğunda ilk sana haber vereceğiz.");
});
```

`makeForm(action)`, Task 2'deki alanlarla gerçek formu birebir kurar (`required` dahil) ve e-posta alanını varsayılan olarak "test@ornek.co" ile doldurur. Böylece `requestSubmit` tarayıcı doğrulamasından geçer.

- [ ] **Step 2: Testin başarısız olduğunu gör**

`tests/signup-form.test.html` dosyasını tarayıcıda aç. Beklenen: `signup-form.js` henüz olmadığı için testler "RitmaSignup is not defined" hatasıyla ✗ gösteriyor.

- [ ] **Step 3: `signup-form.js` dosyasını yukarıdaki arayüzle yaz**

- [ ] **Step 4: Testlerin geçtiğini gör**

Test sayfasını yenile. Beklenen: "7/7 geçti" yazıyor ve Console'da hata yok.

- [ ] **Step 5: Sayfada uçtan uca kontrol**

`index.html` dosyasını aç, geçerli bir e-posta yazıp "Kaydol"a bas. Beklenen: hiçbir ağ isteği gitmiyor (Network sekmesi boş), düğmenin altında "Kayıt henüz açık değil. Çok yakında burada olacak." mesajı hata renginde görünüyor ve düğme yeniden basılabilir halde.

- [ ] **Step 6: Commit**

```bash
git add signup-form.js tests/signup-form.test.html index.html
git commit -m "feat: erken erişim formu gönderimi ve testleri"
```

---

### Task 4: CLAUDE.md güncellemesi

**Files:**
- Modify: `CLAUDE.md`

- [ ] **Step 1: Güncelle**

"Proje Özeti" bölümüne sayfanın artık hero, sorun, nasıl çalışır, kimler için, erken erişim formu ve alt bilgiden oluştuğu yazılacak. Kurallar bölümündeki "Kaydın nasıl alınacağına henüz karar verilmedi" maddesi şununla değiştirilecek: "Kayıt sayfa içi formla alınır. Form servisi henüz seçilmedi. Seçilince `index.html` içindeki `.signup__form` öğesinin `action` değerine servis adresi yazılır." Dosyalar listesine `signup-form.js` ve `tests/signup-form.test.html` eklenecek. Komutlar bölümüne de testlerin `tests/signup-form.test.html` dosyası tarayıcıda açılarak çalıştırıldığı yazılacak.

- [ ] **Step 2: Commit**

```bash
git add CLAUDE.md
git commit -m "docs: CLAUDE.md yeni bölümler ve form için güncellendi"
```
