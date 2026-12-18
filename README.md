# Ritma

Danışman, koç, eğitmen ve diyetisyen gibi serbest çalışan hizmet sağlayıcılar için randevu ve müşteri takip sistemi.

**Durum:** MVP v1.0 (2026-12). Azure App Service'te ücretsiz (F1) plan üzerinde test yayınında çalışıyor.

## Neler var

- **Sağlayıcı paneli** (`/app/`): kayıt ve giriş; **Bugün**, **Müşteriler**, **Takvim** (haftalık ve aylık), **Ayarlar**.
- **Müşteriler:** yalnızca ad soyad ve telefon zorunlu. Müşteri, sağlayıcı + telefon + tam ad ile tekildir; aynı telefonu paylaşan farklı kişiler ayrı kayıttır.
- **Danışan sayfaları:** rezervasyon linki (`/r/{slug}`) ve iptal linki (`/r/iptal/{anahtar}`). Rezervasyon, var olan müşteri kaydını değiştirmez; formda yazılan ad ve e-posta randevuda saklanır.
- **Veri:** PostgreSQL (Neon). Bağlantı değeri verilmezse veriler bellekte tutulur.

## Yapı

| Klasör | İçerik |
|---|---|
| `backend/` | .NET 10 Minimal API (`/api/...`), iş kuralları, PostgreSQL depoları, şema betikleri |
| `frontend/` | Sayfaları sunan ve `/api` isteklerini API'ye ileten .NET uygulaması; sayfalar yalnızca HTML, CSS ve JavaScript |
| `docs/` | Tasarım belgeleri, Azure yayın rehberi, canlı test notları |
| `.github/workflows/` | `main`'e girince test ve Azure'a yayın |

## Yerelde çalıştırma

```bash
dotnet run --project backend/src/Ritma.Api          # API, http://localhost:5028
dotnet run --project frontend/src/Ritma.Frontend    # sayfalar, http://localhost:5030
```

Uygulama `http://localhost:5030` adresinden açılır. Development'ta demo hesabı: `demo@ritma.local` / `demo1234`. Veritabanı bağlantısı gizli değer dosyasından okunur; şablon `backend/.env.example`.

## Testler

```bash
dotnet test backend/Ritma.sln
dotnet test frontend/Ritma.Frontend.sln
```

PostgreSQL testleri yalnızca ayrı ve işaretli bir test veritabanında çalışır; tarayıcı ve uçtan uca testler `frontend/src/Ritma.Frontend/wwwroot/tests/` altındadır. Ayrıntılar `CLAUDE.md` içinde.

## Yayın

- Rehber: `docs/deployment/azure-free-test.md`
- Canlı test sonuçları ve migration kontrolleri: `docs/testing/live-test-plan.md`

## Bilinen sınırlar (MVP v1.0)

- Azure'da istek sınırı (kayıt, giriş, rezervasyon) bütün kullanıcılar için ortaktır.
- Ücretsiz planda uygulama boşta kalınca uyur; ilk açılış uzun sürebilir. Çalışma süresi garantisi yoktur.
- Mobil uygulama henüz yok.
