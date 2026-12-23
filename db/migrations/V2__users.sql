-- V2__users.sql
-- Identity & users: the account, one row per signed-in session, the external
-- sign-in identities linked to it, and its (dormant) subscription tier.

CREATE TABLE users (
    id                     UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    email                  TEXT NOT NULL UNIQUE,
    password_hash          TEXT,
    auth_provider          TEXT NOT NULL DEFAULT 'password',
    default_display_name   TEXT NOT NULL,
    locale                 TEXT NOT NULL DEFAULT 'en',
    -- The user's own notifications on/off switch. It belongs to the account, not
    -- the device, so it follows the user to every phone they sign in on.
    notifications_enabled  BOOLEAN NOT NULL DEFAULT TRUE,
    created_at             TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at             TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at             TIMESTAMPTZ
);

-- One row per sign-in. It holds that session's refresh token (only a
-- SHA-256 hash; each refresh replaces it, so a refresh token works once),
-- and its id is the access token's `sid` claim. Logging out soft-deletes
-- the row, which also ends its access tokens. A session can start before
-- the app has a push token, so push_token/platform/phone_model are optional.
CREATE TABLE user_sessions (
    id                        UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id                   UUID NOT NULL REFERENCES users(id),
    push_token                TEXT,
    platform                  TEXT,
    phone_model               TEXT,
    is_active                 BOOLEAN NOT NULL DEFAULT true,
    last_seen_at              TIMESTAMPTZ,
    refresh_token_hash        TEXT,
    refresh_token_expires_at  TIMESTAMPTZ,
    created_at                TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at                TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at                TIMESTAMPTZ
);
CREATE INDEX idx_user_sessions_user_id ON user_sessions(user_id) WHERE deleted_at IS NULL;
CREATE UNIQUE INDEX idx_user_sessions_refresh_token_hash
    ON user_sessions(refresh_token_hash) WHERE refresh_token_hash IS NOT NULL;

-- External sign-in identities (Google, Apple). One row per provider account
-- linked to a user, so one user can sign in with a password, Google and Apple
-- at once. users.password_hash still covers password login; users.auth_provider
-- records how the account was first created.
CREATE TABLE user_logins (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id           UUID NOT NULL REFERENCES users(id),
    -- The provider's stable user id (the ID token's `sub`), not the email,
    -- which can change or be hidden behind Apple's private relay.
    provider_user_id  TEXT NOT NULL,
    provider          TEXT NOT NULL CHECK (provider IN ('google', 'apple')),
    -- false = unlinked: the provider can no longer be used to sign in.
    is_active         BOOLEAN NOT NULL DEFAULT true,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at        TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at        TIMESTAMPTZ
);
CREATE UNIQUE INDEX uq_user_logins_provider_user ON user_logins(provider, provider_user_id) WHERE deleted_at IS NULL;
CREATE INDEX idx_user_logins_user_id ON user_logins(user_id) WHERE deleted_at IS NULL;

-- Monetization: dormant, feature-flagged (inactive until FeatureHub flips the
-- flag). Deliberately minimal, it must not shape the core schema beyond this table.
CREATE TABLE user_subscriptions (
    id             UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id        UUID NOT NULL UNIQUE REFERENCES users(id),
    tier           TEXT NOT NULL DEFAULT 'free' CHECK (tier IN ('free', 'paid')),
    activated_at   TIMESTAMPTZ,
    created_at     TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at     TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at     TIMESTAMPTZ
);
