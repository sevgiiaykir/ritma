-- Aynı telefonu paylaşan farklı kişiler ayrı müşteri olabilsin: tekillik telefon yerine
-- (sağlayıcı, telefon, sadeleştirilmiş ad) üzerinden sağlanır. Danışmanlar arası ayrım değişmez.
-- Eski kural yenisinden daha katı olduğu için mevcut satırlar yeni indeksi bozamaz; veri silinmez.

-- TextFolding.Fold artık aradaki boşluk dizilerini de tek boşluğa indiriyor; kayıtlı değerler buna uydurulur.
-- Türkçe harf sadeleştirmesi SQL'de yapılmaz, yalnızca boşluklar düzenlenir.
UPDATE clients
SET full_name_folded = regexp_replace(full_name_folded, '\s+', ' ', 'g')
WHERE full_name_folded ~ '\s\s|[^ \S]';

ALTER TABLE clients DROP CONSTRAINT clients_provider_id_phone_key;
CREATE UNIQUE INDEX clients_provider_phone_name_key ON clients (provider_id, phone, full_name_folded);

-- Linkten alınan randevuda formda yazılan ad ve e-posta. Eski randevularda boş kalır.
ALTER TABLE appointments ADD COLUMN booked_name text;
ALTER TABLE appointments ADD COLUMN booked_email text;
