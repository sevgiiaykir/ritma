-- Google ile giriş: hesap, Google'ın değişmeyen kullanıcı numarasıyla (sub) bulunur.
-- Google ile açılan hesabın parolası olmayabilir; mevcut satırlar değişmez.
ALTER TABLE providers ADD COLUMN google_subject text;
CREATE UNIQUE INDEX providers_google_subject_key ON providers (google_subject);
ALTER TABLE providers ALTER COLUMN password_hash DROP NOT NULL;
ALTER TABLE providers ADD CONSTRAINT providers_sign_in_method_check
    CHECK (password_hash IS NOT NULL OR google_subject IS NOT NULL);
