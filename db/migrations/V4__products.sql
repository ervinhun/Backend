-- V4__products.sql
-- Product data & expiry defaults. `product_categories` is a flat lookup list;
-- `product_types` holds the per-type default shelf life that feeds the expiry
-- fallback chain; `product_catalog` is the Open Food Facts cache ("cache, don't
-- mirror", filled in lazily as users scan); `expiry_overrides` is the
-- owner-configurable layer on top of the type defaults (most-specific wins:
-- product+container match -> product-only match -> container default -> global fallback).

CREATE TABLE product_categories (
    id          UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    name        TEXT NOT NULL UNIQUE,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at  TIMESTAMPTZ
);

-- Per-storage shelf life is filled from the USDA FoodKeeper data by DbInitializer
-- (DataAccess/Seed/foodkeeper.json). Null where FoodKeeper has no recommendation for
-- that storage (e.g. don't freeze); default_expiry_days stays the fallback.
CREATE TABLE product_types (
    id                    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    category_id           UUID REFERENCES product_categories(id),
    name                  TEXT NOT NULL,
    default_expiry_days   INT NOT NULL,
    pantry_expiry_days    INT,
    fridge_expiry_days    INT,
    freezer_expiry_days   INT,
    created_at            TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at            TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at            TIMESTAMPTZ
);
CREATE INDEX idx_product_types_category_id ON product_types(category_id) WHERE deleted_at IS NULL;
-- DbInitializer matches seeded types by category and name.
CREATE UNIQUE INDEX uq_product_types_category_name
    ON product_types(category_id, name)
    WHERE deleted_at IS NULL;

CREATE TABLE product_catalog (
    id                 UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    barcode            TEXT NOT NULL UNIQUE,
    product_type_id    UUID REFERENCES product_types(id),
    name               TEXT NOT NULL,
    image_url          TEXT,
    source             TEXT NOT NULL DEFAULT 'open_food_facts',
    raw_lookup_data    JSONB,
    cached_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_at         TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at         TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at         TIMESTAMPTZ
);

CREATE TABLE expiry_overrides (
    id                  UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    fridge_id           UUID NOT NULL REFERENCES fridges(id),
    container_type      TEXT CHECK (container_type IN ('fridge', 'freezer', 'pantry')),
    product_type_id     UUID REFERENCES product_types(id),
    expiry_days         INT NOT NULL,
    created_by_user_id  UUID NOT NULL REFERENCES users(id),
    created_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at          TIMESTAMPTZ
);
-- COALESCE is needed because Postgres treats NULL <> NULL in a plain
-- unique constraint (two rows with the same fridge_id and both
-- container_type IS NULL would otherwise NOT collide) — this collapses
-- nulls into a real sentinel so "one override per specificity tier" is
-- actually enforced.
CREATE UNIQUE INDEX uq_expiry_overrides_scope
    ON expiry_overrides(fridge_id, COALESCE(container_type, ''), COALESCE(product_type_id, '00000000-0000-0000-0000-000000000000'))
    WHERE deleted_at IS NULL;

-- Plain-language starter categories. DbInitializer fills in the types from
-- DataAccess/Seed/foodkeeper.json, which uses the same 16 names.
INSERT INTO product_categories (name) VALUES
    ('Baby Food'),
    ('Bakery'),
    ('Baking & Cooking'),
    ('Dairy & Eggs'),
    ('Deli & Leftovers'),
    ('Drinks'),
    ('Fish & Seafood'),
    ('Frozen'),
    ('Fruit'),
    ('Grains, Beans & Pasta'),
    ('Meat'),
    ('Pantry'),
    ('Plant Proteins'),
    ('Poultry'),
    ('Sauces & Condiments'),
    ('Vegetables');
