# Proje Kuralları (Antigravity)

Bu dosya Antigravity için ana giriş dosyasıdır. Projenin tüm kurallarının **tek kaynağı [CLAUDE.md](CLAUDE.md)** dosyasıdır; kurallar buraya kopyalanmaz, doğrudan `CLAUDE.md`'den okunur.

> **Neden doğrudan gömülmedi?** `CLAUDE.md` yaklaşık 32 KB olduğu için Antigravity'nin dosya başına 24.000 bayt kural sınırını aşar; `@[...]` ile gömülürse son bölümler (`Git`, `Bilinen sorunlar`, `Yasaklar`) kesilebilir. Bu yüzden gerektiğinde `read_file` aracıyla `CLAUDE.md` okunur.

## Gizli Değer Dosyaları (Zorunlu Yasak)

- Hiçbir gizli değer dosyasını (`.env`, `.env.local`, `.env.*.local` ve diğer `.env.*` dosyalarını) **okuma, değiştirme, oluşturma, arama veya komutla ekrana yazdırma**.
- Yalnızca örnek şablon olan `.env.example` dosyası okunabilir.
- Bu kural `.agents/hooks.json` ve `.agents/hooks/block-env-read.ps1` kancasıyla teknik olarak da uygulanır; bu kancayı ve bu kuralı devre dışı bırakma, gevşetme veya etrafından dolaşmaya çalışma.
- Bir ayar değerinin doğru girildiğini doğrulamak gerekirse kullanıcıdan uygulamayı çalıştırıp sonucu paylaşmasını iste.
- Terminal komutlarında gereksiz yere gizli değer dosya adını geçirme; açıklama yazarken "gizli değer dosyası" ifadesini kullan.

## Ana Kural Kaynağı: `CLAUDE.md`

Bir görevde ilgili konuya girmeden önce mutlaka `read_file` ile `CLAUDE.md` içindeki ilgili bölümü (veya tamamını) oku ve eksiksiz uygula:

| Konu / Durum | `CLAUDE.md` bölümü |
|---|---|
| Projenin amacı, dili (kullanıcıyla ve UI'da Türkçe), mimari özet | `Proje Özeti` |
| Klasör düzeni, tanıtım sayfası yapısı | `Depo yapısı` |
| İzin verilen diller, paketler, kısıtlar | `Teknoloji` |
| Sunucu başlatma, testler, E2E, demo verisi, CI, Azure komutları | `Komutlar` |
| Kodlama, isimlendirme, CSS, güvenlik, veritabanı, proxy, Google girişi, tarih/saat kuralları | `Kurallar` |
| Branch, commit, push, merge, PR onay ve mesaj kuralları | `Git` |
| Bilinen test/E2E/Azure sorunları | `Bilinen sorunlar` |
| Yasaklı araçlar, paketler ve işlemler | `Yasaklar` |

## Antigravity'ye Özgü Uyarlamalar

`CLAUDE.md` Claude Code için yazıldığı için aşağıdaki ortam farkları Antigravity'de şu şekilde uygulanır:

- **Dil ve ton:** Kullanıcıyla ve kullanıcıya görünen tüm metinlerde Türkçe kullanılır (`CLAUDE.md` ile aynı).
- **Dosya / klasör / kod adları:** İngilizce olur; Türkçe dosya adı kullanılmaz (`CLAUDE.md` ile aynı).
- **Kabuk farkı (Windows):** `CLAUDE.md`'deki bazı komut örnekleri Git Bash içindir (`&&`, `grep`, `VAR=x komut`, `cygpath`). Antigravity'de `run_command` **Windows PowerShell 5.1** çalıştırır; komutları PowerShell karşılıklarıyla uyarla (`;`, `Select-String`, `$env:VAR='x'`, vb.).
- **Kanca ve izin dosyaları:** `CLAUDE.md`'de geçen `.claude/settings.json` ve `.claude/hooks/block-env-read.sh` Claude Code içindir. Antigravity tarafındaki karşılıkları `.agents/hooks.json` ve `.agents/hooks/block-env-read.ps1` dosyalarıdır; `.claude/` dosyalarına dokunma.
- **Git onay kuralı:** `CLAUDE.md`'deki Git kuralları Antigravity için de aynen geçerlidir — kullanıcı her işlem için ayrı onay vermeden commit, push, merge yapılmaz ve PR açılmaz. Commit mesajları Türkçe olur (`feat:`/`fix:` gibi ön ekler kullanılabilir).
- **Commit katkıcı satırı (`Co-Authored-By`):** Bundan sonraki her Antigravity commit mesajının en sonuna boş bir satırdan sonra şu satır eklenir:
  `Co-Authored-By: Antigravity <noreply@google.com>`
- **Demo sıfırlama ve test veritabanı:** `--reset-demo-data` / `--Demo:ResetData=true` bayrakları yalnızca kullanıcının o seferlik açık onayıyla kullanılır. `public.ritma_test_database_marker` tablosu oluşturulmaz/silinmez.
- **Kural çelişkisi:** `AGENTS.md` ile `CLAUDE.md` arasında bir çelişki olursa daha kısıtlayıcı güvenlik kuralı geçerlidir; diğer konularda `CLAUDE.md` esas alınır.
