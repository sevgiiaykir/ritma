-- Türkçe karakter duyarsız müşteri araması için adın sadeleştirilmiş hali (TextFolding.Fold).
-- Değer C#'ta hesaplanıp depo tarafından yazılır; SQL'de Türkçe sadeleştirme yapılmaz.
-- Geçici varsayılan, varsa eski satırların betiği bozmaması içindir; hemen kaldırılır.
ALTER TABLE clients ADD COLUMN full_name_folded text NOT NULL DEFAULT '';
ALTER TABLE clients ALTER COLUMN full_name_folded DROP DEFAULT;
