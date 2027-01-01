-- V8__foodkeeper_fridge_times.sql
-- The first FoodKeeper seed had no fridge time for these types, so the app never
-- offered them for the fridge (milk among them). New databases get the times from
-- the corrected DataAccess/Seed/foodkeeper.json; this fills them in on existing ones,
-- only where the type still has no fridge time, so an edited type is left as it is.
-- Deleted types stay as they are, as DbInitializer leaves them.

UPDATE product_types AS t
SET fridge_expiry_days  = v.fridge_days,
    pantry_expiry_days  = COALESCE(t.pantry_expiry_days, v.pantry_days),
    -- As DbInitializer picks it: the fridge time first.
    default_expiry_days = v.fridge_days
FROM (VALUES
    ('Dairy & Eggs',   'Milk (plain or flavored)', 7,  NULL),
    ('Vegetables',     'Tomatoes',                 3,  7),
    ('Bakery',         'Pie crust (refrigerated)', 14, NULL),
    ('Bakery',         'Ready-to-bake pie crust',  14, NULL),
    ('Bakery',         'Puff pastry',              3,  NULL),
    ('Bakery',         'Cookie dough',             14, NULL),
    ('Fish & Seafood', 'Surimi seafood',           14, NULL),
    ('Poultry',        'Chicken nuggets, patties', 2,  NULL)
) AS v (category, name, fridge_days, pantry_days)
JOIN product_categories AS c ON c.name = v.category
WHERE t.category_id = c.id
  AND t.name = v.name
  AND t.fridge_expiry_days IS NULL
  AND t.deleted_at IS NULL;
