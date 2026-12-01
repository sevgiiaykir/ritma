---
name: refine-prompt
description: Use when a new request is vague or leaves open choices that would significantly change the result (e.g. "X'i iyileştir", "daha kullanışlı yap"), or when the user runs /refine-prompt. Not for clear requests, information questions, short replies such as "devam", "onay" or "evet", or answers to a question Claude asked.
---

# Prompt'u netleştirme

Belirsiz bir isteği, işe başlamadan önce daha iyi bir prompt'a dönüştür. Kullanıcıya gösterdiğin her şey Türkçe olsun.

## Daha iyi prompt

**Niyeti değiştirmeden, sonucu etkileyecek belirsizlikleri gideren en kısa prompt'tur.**

1. **Niyete sadık:** Kullanıcının istemediği özellik ya da iş eklenmez.
2. **Amacı belli:** Ne istendiği, biliniyorsa nedeni yazılır.
3. **Sınırı belli:** Gerekiyorsa neyin değişeceği ve neye dokunulmayacağı yazılır.
4. **Projeye dayalı:** Proje bilgileri doğrulanır, `CLAUDE.md` kuralları tekrarlanmaz.
5. **Sonucu kontrol edilebilir:** İşin bittiğinin nasıl anlaşılacağı bellidir.
6. **Varsayımları görünür:** Kullanıcının söyledikleri, projede bulunanlar ve varsayımlar birbirine karışmaz.
7. **Gerektiği kadar ayrıntılı:** Kullanıcı belirtmediyse çözüm yöntemi dayatılmaz.

## Akış

"Devam et, ama Takvim'i de iyileştir" gibi bir mesaj yeni bir istek içerir. Kısa cevap sayılmaz.

1. **İsteği belirle.** `/refine-prompt` isteksiz çağrıldıysa hangi isteğin netleştirileceğini sor. İstek netse değiştirme, net olduğunu söyle ve işe başla. Uzunluk tek başına belirsizlik değildir.
2. **Araştır.** Konuşmaya, `CLAUDE.md`'ye, ilgili diğer `.md` belgelerine ve koda bak. Gerekli bilgi bunlarda varsa sorma. Dosya değiştirme.
3. **Sor.** Yalnızca cevabı sonucu önemli ölçüde değiştirecek ve araştırmada bulunamayan konuları sor. Diğer belirsizliklerde makul bir varsayım yap.
   - En önemli konudan başla. Her seferinde `AskUserQuestion` ile tek bir seçenekli soru sor. Araç yoksa soruyu ve seçenekleri mesajda yaz, kullanıcının kendi cevabını da yazabileceğini belirt.
   - Bir prompt için toplam en fazla 5 soru sor. Bu bir hedef değil, üst sınırdır. Sonra kalan önemli belirsizlikleri onay bekleyen varsayım olarak yaz.
   - Kullanıcı "sen karar ver" ya da "soru sorma" derse ilgili kararları sana bırakmıştır. Seçimlerini prompt'ta göster, bunlar için onay isteme.
   - Kullanıcı cevap yerine yeni bir istek yazarsa eskisini bırak, yeni istekle 1. adıma dön. Soru sayısı sıfırlanır.
4. **Prompt'u göster.** Aşağıdaki biçimi kullan.
5. **Onay bekle ya da başla.**
   - Onay bekleyen varsayım varsa onay iste ve cevabı bekle. Onay sorusu 5 soruya dahil değildir.
   - Kullanıcı onaylarsa başla. Bir varsayımı düzeltirse prompt'u güncelleyip göster. Düzeltme yeni bir varsayım getirmediyse yeniden onay istemeden başla, getirdiyse yalnızca yeni varsayım için onay iste.
   - Onay bekleyen varsayım yoksa prompt'u gösterip hemen başla.

**İstek proje kurallarıyla çelişiyorsa** çelişkiyi söyle ve nasıl ilerleneceğini sor. Çelişki çözülmeden işe başlama, isteği sessizce değiştirme. "Sen karar ver" ya da "soru sorma" bu kuralı kaldırmaz. Bu soru 5 soru sınırına dahildir. Sınır dolduysa soru sormadan çelişkiyi açıkla ve kullanıcının kararını bekle.

## Prompt biçimi

> **Prompt:** …
>
> **Onay bekleyen varsayımlar:** …

Varsayım yoksa ikinci bölümü yazma.

## Sonraki adım

- **Yeni özellik:** Prompt'u ve cevapları `superpowers:brainstorming`'e aktar, cevaplanmış soruları yeniden sorma. Onun kendi soruları ve tasarım onayı geçerlidir, 5 soru sınırına dahil değildir.
- **Diğer işler:** Prompt'u ilgili skill'de kullan (ör. hata düzeltmede `superpowers:systematic-debugging`). Uygun skill yoksa doğrudan işe başla.
- Prompt onayı ya da kararların sana bırakılması commit, push, merge veya PR onayı sayılmaz.

## Örnek

**İstek:** "Müşteriler sekmesini iyileştir"

**Soru:** "Müşteriler sekmesinde seni en çok ne zorluyor?" (seçenekli)

**Cevap:** "Telefonda aradığım kişiyi bulmak uzun sürüyor."

> **Prompt:** Müşteriler sekmesinde, telefonda aranan kişiyi daha hızlı bulmayı sağla. Önce bunu yavaşlatan nedeni bul.
>
> **Onay bekleyen varsayımlar:**
> - Müşteri ekleme ve düzenleme akışı değişmeyecek.
> - 360 piksel genişlikte bir müşteriyi bulmak için gereken adım sayısı azalınca iş bitmiş sayılacak.

Varsayım olduğu için burada dur ve kullanıcının onayını bekle.
