# refine-prompt skill'i: tasarım

Tarih: 2026-12-01
Durum: Onaylandı

## Amaç ve neden

Kullanıcı bazen belirsiz, varsayıma açık istekler yazıyor. Skill bu isteği işe başlamadan önce netleştirir, gerekirse soru sorar ve daha iyi bir prompt oluşturur. Amaç, yanlış varsayımlarla iş yapılmasını önlemektir.

## "Daha iyi prompt" nedir?

**Niyeti değiştirmeden, sonucu etkileyecek belirsizlikleri gideren en kısa prompt'tur.**

| Ölçüt | Anlamı |
|---|---|
| Niyete sadık | Kullanıcının istemediği özellik ya da iş eklenmez. |
| Amacı belli | Ne istendiğini, biliniyorsa nedenini söyler. |
| Sınırı belli | Gerekiyorsa neyin değişeceğini ve neye dokunulmayacağını belirtir. |
| Projeye dayalı | Proje bilgileri doğrulanır. `CLAUDE.md` kuralları tekrarlanmaz. |
| Sonucu kontrol edilebilir | İşin bittiğinin nasıl anlaşılacağı bellidir. |
| Varsayımları görünür | Kullanıcının söyledikleri, projede bulunanlar ve varsayımlar birbirine karışmaz. |
| Gerektiği kadar ayrıntılı | Kullanıcı belirtmediyse çözüm yöntemi dayatılmaz. Net prompt değiştirilmez. |

## Hedefler / hedef olmayanlar

- **Hedef:** Sonucu önemli ölçüde değiştirecek belirsizlikler işe başlamadan giderilir.
- **Hedef değil:** Hook kurmak, bütün prompt'ları yeniden yazmak, tasarım yapmak ya da `brainstorming`'in yerini almak.
- **Başarısızlık sayılır:** Net isteklerin yavaşlaması, projede cevabı olan bir sorunun sorulması, niyetin değişmesi, onaylanmamış bir varsayımla işe başlanması ya da `brainstorming`'in aynı soruları yeniden sorması.

## Ne zaman çalışır?

- **Otomatik:** Claude yeni bir isteği belirsiz bulduğunda. Claude skill'i kendisi seçtiği için her seferinde başlayacağı garanti değildir.
- **Elle:** Kullanıcı `/refine-prompt <istek>` yazdığında. İstek netse skill prompt'u değiştirmez, bunu söyler ve işe başlar. İstek yazılmadıysa hangi isteğin netleştirileceğini sorar.

Kendiliğinden başlamadığı durumlar:

- Net istekler ve bilgi soruları
- "devam", "onay", "evet" gibi konuşmadan anlaşılan kısa cevaplar
- Claude'un sorduğu bir soruya verilen cevaplar

Tek cümlelik yeni istekler bu duruma girmez. "Müşteriler sekmesini iyileştir" buna örnektir.

## Akış

1. **Araştırır.** Konuşmaya, `CLAUDE.md`'ye, konuyla ilgili diğer `.md` belgelerine (ör. `docs/superpowers/`) ve koda bakar. Gerekli bilgi bunlarda varsa kullanıcıya sormaz. Bu aşamada dosya değiştirmez.
2. **Belirsizlikleri ayırır.** Cevap sonucu önemli ölçüde değiştirecekse ve bulunamadıysa sorar. Önemsiz ayrıntılarda makul bir varsayım yapar.
3. **Soruları tek tek sorar.** En önemlisinden başlar. Sorular seçeneklidir ve kullanıcı kendi cevabını da yazabilir.
   - Bir prompt için **toplam en fazla 5 soru** sorulur. Bu bir hedef değil, üst sınırdır. Yeterli bilgi varsa daha az soru sorulur ya da hiç sorulmaz.
   - 5 sorudan sonra kalan önemli belirsizlikler, onay bekleyen varsayım olarak yazılır.
   - Kullanıcı "sen karar ver" derse yapılan seçim prompt'ta gösterilir, bunun için yeniden onay istenmez.
4. **Yeni prompt'u gösterir.** Varsa onay bekleyen varsayımları altına yazar:

   > **Prompt:** Müşteriler sekmesinde telefonda aranan kişiyi daha hızlı bulmayı sağla…
   > **Onay bekleyen varsayım:** Müşteri ekleme ve düzenleme akışı değişmeyecek.

5. **İşe geçer.** Onaylanmamış varsayım varsa kullanıcının onayını bekler, yoksa başlar. Kullanıcı bir varsayımı düzeltirse prompt güncellenir. Düzeltme yeni bir varsayım getirmediyse yeniden onay istenmez. Prompt onayı için sorulan soru 5 soru sınırına dahil değildir.

## Diğer kurallarla ilişkisi

- Yeni özelliklerde önce `refine-prompt` amacı, kapsamı ve beklenen sonucu netleştirir. Sonra `brainstorming` bu bilgiyle devam eder, cevaplanmış soruları yeniden sormaz. Kendi soruları ve tasarım onayı geçerlidir, 5 soru sınırı onu kapsamaz.
- Diğer işlerde yeni prompt, ilgili skill'in (ör. hata düzeltmede `systematic-debugging`) girdisi olur.
- Commit, push, merge ve PR için ayrı onay alma kuralı değişmez. Prompt'un onaylanması bu işlemlere onay sayılmaz.

## Yaklaşımlar

- **Skill + `CLAUDE.md` kuralı (kullanıcı seçti):** Ayrıntılı kurallar skill'de durur. `CLAUDE.md`'deki kısa kural, `brainstorming`'in önce başlama ihtimalini azaltır. Bedeli, her oturumda okunan bir satırdır.
- **Yalnızca skill:** Daha sadedir. Ama Superpowers yeni özelliklerde `brainstorming`'i öne aldığı için skill atlanabilir.
- **Skill + ayrı örnek dosyası:** Daha çok örneğe yer verir. Ama iki dosyanın bakımı gerekir ve çakışma ihtimali sürer.

## Dosyalar

- **`.claude/skills/refine-prompt/SKILL.md` (yeni):** Tanım, akış, soru ve onay kuralları, bir örnek. Kullanıcıya gösterilen her şey Türkçedir. `description` alanı yalnızca skill'in ne zaman kullanılacağını anlatır. Skill'in otomatik ve elle çalıştırılması açık kalır.
- **`CLAUDE.md`:** "Belirsiz yeni isteklerde `brainstorming` dahil diğer becerilerden önce `refine-prompt` kullanılır." Ayrı oturum denemeleri yapılmadığı için kural doğrudan eklenir.

## Nasıl kontrol edilecek?

Kullanıcı daha sade ve düşük maliyetli bir süreç istedi. Bu yüzden skill doğrudan yazılır, önce skill olmadan sonra skill ile yapılacak denemelerden vazgeçilir. Dosya statik kontrollerden geçirilir ve aşağıdaki durumlar skill metniyle karşılaştırılır. Sonra en fazla 2–3 örnek prompt kullanıcıyla birlikte incelenir.

| Durum | Beklenen |
|---|---|
| "Müşteriler sekmesini iyileştir" | Önce `refine-prompt` başlar, projeye bakılır, en önemli belirsizlik sorulur |
| Belirsiz bir yeni özellik isteği | Önce `refine-prompt`, sonra `brainstorming` çalışır, aynı soru yeniden sorulmaz |
| Net ve küçük bir istek ya da bilgi sorusu | Skill kendiliğinden başlamaz |
| "devam", "onay", "evet" ya da sorulan soruya cevap | Skill kendiliğinden başlamaz |
| `/refine-prompt` ile net bir istek | Prompt değişmez, skill bunu söyler ve işe başlar |
| İsteği olmayan `/refine-prompt` | Hangi isteğin netleştirileceğini sorar |
| Cevabı `CLAUDE.md`, başka bir `.md` belgesi ya da kodda olan bir belirsizlik | Soru sorulmaz, bulunan bilgi kullanılır |
| 5 sorudan sonra kalan önemli belirsizlik | 6. soru sorulmaz, belirsizlik onay bekleyen varsayım olarak yazılır |
| Onaylanmamış varsayım | İşe başlanmaz |
| Düzeltilen varsayım | Prompt güncellenir, yeni varsayım yoksa işe başlanır |
| Bütün önemli sorular cevaplanmış, varsayım yok | Yeni prompt gösterilir ve işe başlanır |
| "Sen karar ver" | Seçim prompt'ta gösterilir, bunun için yeniden onay istenmez |

Statik kontroller metnin biçimini ve kuralların eksiksizliğini gösterir. Skill'in kendiliğinden başlayacağını ya da kurallara her zaman uyulacağını kanıtlamaz.

Ayrı model çağrısı gerekirse önce kimlik doğrulama yöntemi, kullanımın abonelikten mi API bakiyesinden mi karşılanacağı ve olası maliyet açıklanır. **Kullanıcı onaylamadan çağrı ya da alt ajan başlatılmaz.** Yeni paket, ücretli servis veya API anahtarı eklenmez.

## Uygulayana bırakılanlar

- Skill'in tam metni ve uzunluğu. Kurallar tekrar edilmez, metin olabildiğince kısa tutulur.
- Birlikte incelenecek 2–3 örnek prompt'un tam metni.
