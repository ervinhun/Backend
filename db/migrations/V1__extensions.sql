-- V1__extensions.sql
-- Foundational setup used by every table below: the UUID generator and
-- the one trigger function every table's `updated_at` column relies on.

CREATE EXTENSION IF NOT EXISTS pgcrypto;

-- Bumps `updated_at` on every UPDATE, server-side, never client-trusted.
-- Attached to each table by V7__triggers.sql, once every table exists.
CREATE OR REPLACE FUNCTION set_updated_at()
RETURNS TRIGGER AS $$
BEGIN
    NEW.updated_at = now();
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;
