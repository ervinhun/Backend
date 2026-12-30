-- V5__items.sql
-- Items & the pending-scan flow, plus what hangs off them: the notification
-- dispatch log and the activity log.

CREATE TABLE esp32_devices (
    id            UUID PRIMARY KEY,  -- the device's own factory-programmed GUID, not server-generated
    fridge_id     UUID REFERENCES fridges(id),
    name          TEXT,
    paired_at     TIMESTAMPTZ,
    last_seen_at  TIMESTAMPTZ,
    created_at    TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at    TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at    TIMESTAMPTZ
);
CREATE INDEX idx_esp32_devices_fridge_id ON esp32_devices(fridge_id) WHERE deleted_at IS NULL;

-- The tracked inventory. expiry_date is the day it must be eaten by (what reminders
-- use); best_before is the printed date of an item whose expiry_date moved forward
-- when it was opened. changed_at is when someone made the change, which for an
-- offline change is earlier than when it got here (updated_at): the later
-- changed_at wins when the app syncs its offline copy.
CREATE TABLE items (
    id                   UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    container_id         UUID NOT NULL REFERENCES containers(id),
    product_catalog_id   UUID REFERENCES product_catalog(id),
    name                 TEXT NOT NULL,
    category_id          UUID REFERENCES product_categories(id),
    amount               TEXT,
    unit                 TEXT,
    image_url            TEXT,
    added_by_user_id     UUID NOT NULL REFERENCES users(id),
    added_at             DATE NOT NULL DEFAULT current_date,
    expiry_date          DATE NOT NULL,
    comment              TEXT,
    status               TEXT NOT NULL DEFAULT 'active' CHECK (status IN ('active', 'consumed', 'expired', 'removed')),
    product_type_id      UUID REFERENCES product_types(id),
    best_before          DATE,
    opened_on            DATE,
    changed_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at           TIMESTAMPTZ
);
CREATE INDEX idx_items_container_id ON items(container_id) WHERE deleted_at IS NULL;
CREATE INDEX idx_items_expiry_date ON items(expiry_date) WHERE deleted_at IS NULL AND status = 'active';

-- ESP32 barcode scans awaiting user confirmation (capped at 10 active rows
-- per fridge at the application layer, not here).
CREATE TABLE pending_scans (
    id                   UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    fridge_id            UUID NOT NULL REFERENCES fridges(id),
    esp32_device_id      UUID REFERENCES esp32_devices(id),
    barcode              TEXT NOT NULL,
    product_catalog_id   UUID REFERENCES product_catalog(id),
    status               TEXT NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'confirmed', 'dismissed', 'expired_unconfirmed')),
    confirmed_item_id    UUID REFERENCES items(id),
    created_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at           TIMESTAMPTZ
);
CREATE INDEX idx_pending_scans_fridge_status ON pending_scans(fridge_id, status) WHERE deleted_at IS NULL;

-- Per item and stage: did the notification go out, and to how many devices.
CREATE TABLE notification_dispatches (
    id                       UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    item_id                  UUID NOT NULL REFERENCES items(id),
    stage                    TEXT NOT NULL CHECK (stage IN ('warning', 'expiry')),
    sent                     BOOLEAN NOT NULL DEFAULT false,
    devices_notified_count   INT NOT NULL DEFAULT 0,
    sent_at                  TIMESTAMPTZ,
    created_at               TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at               TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at               TIMESTAMPTZ
);
CREATE UNIQUE INDEX uq_notification_dispatches_item_stage ON notification_dispatches(item_id, stage) WHERE deleted_at IS NULL;

-- Owner-only audit trail. Append-only from the app's perspective, but the
-- standard columns are kept for schema consistency.
CREATE TABLE activity_log_entries (
    id          UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    fridge_id   UUID NOT NULL REFERENCES fridges(id),
    user_id     UUID NOT NULL REFERENCES users(id),
    item_id     UUID REFERENCES items(id),
    action      TEXT NOT NULL,
    details     JSONB,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at  TIMESTAMPTZ
);
CREATE INDEX idx_activity_log_fridge_id ON activity_log_entries(fridge_id) WHERE deleted_at IS NULL;
