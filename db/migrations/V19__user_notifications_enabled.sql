-- V19__user_notifications_enabled.sql
-- The user's own notifications on/off switch. It belongs to the account, not the
-- device, so it follows the user to every phone they sign in on.

ALTER TABLE users
    ADD COLUMN notifications_enabled BOOLEAN NOT NULL DEFAULT TRUE;
