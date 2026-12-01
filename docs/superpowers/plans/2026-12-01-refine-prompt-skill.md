# refine-prompt Skill'i Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans. Bu plan model çağrısı ve alt ajan olmadan, tek oturumda uygulanır.

**Goal:** Belirsiz istekleri işe başlamadan önce netleştiren `refine-prompt` skill'i bu projeye eklenir.

**Architecture:** Kurallar tek bir `SKILL.md` dosyasında durur. `CLAUDE.md`'ye sırayı belirten tek satır eklenir.

**Tech Stack:** Markdown

**Spec:** `docs/superpowers/specs/2026-12-01-refine-prompt-skill-design.md`

Kullanıcı ilk plandaki ayrı model çağrılarını onaylamadı ve daha sade, düşük maliyetli bir süreç istedi. O denemeler ve alt ajanla son inceleme plandan çıkarıldı.

## Global Constraints

- Skill'in yolu `.claude/skills/refine-prompt/SKILL.md`. Metni ve kullanıcıya gösterilenler Türkçedir. Frontmatter'da yalnızca `name` ve `description` bulunur, `description` İngilizcedir.
- Frontmatter'dan sonraki bölüm en fazla 600 kelimedir.
- Ayrı model çağrısı yapılmaz, alt ajan başlatılmaz. Gerekirse önce spec'teki bilgiler açıklanır ve onay alınır.
- Yeni paket, ücretli servis ya da API anahtarı eklenmez. Hook eklenmez.
- Kullanıcı açıkça onaylamadan commit, push, merge ve PR yapılmaz.
- Frontend planı bu işin dışındadır.

## Review Focus

1. "Devam et, ama X'i de iyileştir" mesajı yeni bir istek olarak ele alınmalı.
2. "Soru sorma, sen karar ver" denirse seçimler prompt'ta gösterilmeli, bunlar için onay istenmemeli.
3. Cevap yerine yeni bir istek yazılırsa eski istek bırakılmalı.
4. İstek proje kurallarıyla çelişirse sessizce değiştirilmemeli, işe başlanmamalı.
5. Uzun ama net istek belirsiz sayılmamalı.

---

### Task 1: Skill, `CLAUDE.md` kuralı ve statik kontroller

**Files:**
- Create: `.claude/skills/refine-prompt/SKILL.md`
- Modify: `CLAUDE.md` (`## Kurallar` bölümünün sonu)

- [x] **Adım 1:** `SKILL.md` dosyasını spec'e ve Review Focus'a göre yaz.
- [x] **Adım 2:** Spec'teki satırı `CLAUDE.md`'ye ekle.
- [x] **Adım 3:** Statik kontrolleri yap. Beklenen: frontmatter geçerli, ad klasörle aynı, `description` en fazla 500 karakter, kelime sınırı aşılmamış, dosya UTF-8 (BOM yok) ve git tarafından yok sayılmıyor, anılan skill'ler kurulu, yalnızca beklenen dosyalar değişmiş.
- [x] **Adım 4:** Spec'teki her durumu ve Review Focus'taki her maddeyi skill metnindeki kuralla karşılaştır. Çelişki ya da eksik varsa düzelt ve kontrolleri yeniden yap.
- [ ] **Adım 5:** Sonuçları ve kontrollerin neyi kanıtlamadığını kullanıcıya bildir.

### Task 2: Örnek prompt'ları birlikte inceleme

- [ ] **Adım 1:** En fazla 2–3 örnek prompt için skill metnine göre beklenen davranışı göster ve kullanıcının görüşünü al. Bunların gerçek deneme sonucu olmadığını belirt.
- [ ] **Adım 2:** Kullanıcının istediği düzeltmeleri yap ve statik kontrolleri yeniden çalıştır.
