CREATE EXTENSION IF NOT EXISTS btree_gist;

CREATE TABLE providers (
    id                      uuid        PRIMARY KEY,
    email                   text        NOT NULL,
    display_name            text        NOT NULL,
    password_hash           text        NOT NULL,
    slug                    text        NOT NULL UNIQUE CHECK (slug ~ '^[a-z0-9-]+$'),
    session_length_minutes  integer     NOT NULL CHECK (session_length_minutes > 0),
    working_hours           jsonb       NOT NULL,
    created_at              timestamptz NOT NULL
);
-- Bellekteki depo e-postayı büyük/küçük harf duyarsız karşılaştırıyor.
CREATE UNIQUE INDEX providers_email_key ON providers (lower(email));

CREATE TABLE clients (
    id           uuid        PRIMARY KEY,
    provider_id  uuid        NOT NULL REFERENCES providers (id),
    full_name    text        NOT NULL,
    phone        text        NOT NULL,          -- normalize edilmiş
    email        text,
    birth_date   date,
    gender       text        CHECK (gender IN ('Female', 'Male', 'Unspecified')),
    created_at   timestamptz NOT NULL,
    UNIQUE (provider_id, phone),
    UNIQUE (provider_id, id)                     -- randevu bağının aynı sağlayıcıda kalması için
);

CREATE TABLE appointments (
    id            uuid        PRIMARY KEY,
    provider_id   uuid        NOT NULL REFERENCES providers (id),
    client_id     uuid        NOT NULL,
    start_at      timestamptz NOT NULL,
    end_at        timestamptz NOT NULL,
    status        text        NOT NULL CHECK (status IN ('Scheduled', 'Attended', 'NoShow', 'Cancelled')),
    source        text        NOT NULL CHECK (source IN ('Panel', 'BookingLink')),
    cancel_token  text        NOT NULL UNIQUE,
    cancelled_at  timestamptz,
    cancelled_by  text        CHECK (cancelled_by IN ('Provider', 'Client')),
    created_at    timestamptz NOT NULL,
    CHECK (end_at > start_at),
    -- Randevu yalnızca aynı sağlayıcının müşterisine bağlanabilir.
    FOREIGN KEY (provider_id, client_id) REFERENCES clients (provider_id, id),
    -- Aynı sağlayıcının iptal edilmemiş randevuları çakışamaz (AppointmentRules.Overlaps ve BlocksTime ile aynı).
    EXCLUDE USING gist (provider_id WITH =, tstzrange(start_at, end_at, '[)') WITH &&)
        WHERE (status <> 'Cancelled')
);
CREATE INDEX appointments_provider_start ON appointments (provider_id, start_at);
CREATE INDEX appointments_provider_client ON appointments (provider_id, client_id);
