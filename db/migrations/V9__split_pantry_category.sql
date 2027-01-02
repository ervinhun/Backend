-- V9__split_pantry_category.sql
-- "Pantry" is a place to keep food (a container type, like fridge and freezer), not a kind of food. Its 99
-- FoodKeeper types, and the three sweets the seed gained with V8, move into real categories, four of them
-- new, and the empty Pantry category is deleted.
-- DataAccess/Seed/foodkeeper.json has the same change, so DbInitializer doesn't add the old Pantry types
-- back, and a new database ends up the same. Ids stay, so items and barcodes keep their types.

INSERT INTO product_categories (name) VALUES
    ('Canned & Jarred'),
    ('Herbs & Spices'),
    ('Nuts & Seeds'),
    ('Snacks & Sweets')
ON CONFLICT (name) DO NOTHING;

UPDATE product_types SET category_id = (SELECT id FROM product_categories WHERE name = 'Baking & Cooking')
WHERE category_id = (SELECT id FROM product_categories WHERE name = 'Pantry')
  AND name IN (
    'Almond oil',
    'Avocado Oil',
    'Canola oil',
    'Chocolate syrup',
    'Coconut oil',
    'Corn syrup',
    'Genuine Maple syrup (unopened, glass)',
    'Genuine Maple syrup (unopened, plastic)',
    'Grapeseed oil',
    'Marshmallow crème',
    'Molasses',
    'Pectin',
    'Pudding mixes',
    'Sesame oil',
    'Sunflower oil',
    'Syrup'
  );

UPDATE product_types SET category_id = (SELECT id FROM product_categories WHERE name = 'Canned & Jarred')
WHERE category_id = (SELECT id FROM product_categories WHERE name = 'Pantry')
  AND name IN (
    'Applesauce (commercial)',
    'Beets (pickled)',
    'Canned goods (high acid (such as juices, fruit, pickles, sauerkraut, tomato soup, and foods in vinegar-based sauce))',
    'Canned goods (low acid (such as meat, poultry, fish, gravy, stew, soups, beans, carrots, corn, pasta, peas, potatoes, spinach))',
    'Coconut cream (canned)',
    'Coconut milk (canned)',
    'Fruit cocktail (canned)',
    'Milk (canned evaporated or condensed)',
    'Roasted red peppers (jar)',
    'Seafood (canned)',
    'Sun dried tomatoes (jar)',
    'Tapenade',
    'Tomato paste',
    'Tuna (canned)',
    'Tuna (packet)'
  );

UPDATE product_types SET category_id = (SELECT id FROM product_categories WHERE name = 'Dairy & Eggs')
WHERE category_id = (SELECT id FROM product_categories WHERE name = 'Pantry')
  AND name IN (
    'Milk (shelf-stable)',
    'Milk (ultra-pasteurized)'
  );

UPDATE product_types SET category_id = (SELECT id FROM product_categories WHERE name = 'Drinks')
WHERE category_id = (SELECT id FROM product_categories WHERE name = 'Pantry')
  AND name IN (
    'Instant breakfast drinks (bottled)'
  );

UPDATE product_types SET category_id = (SELECT id FROM product_categories WHERE name = 'Fruit')
WHERE category_id = (SELECT id FROM product_categories WHERE name = 'Pantry')
  AND name IN (
    'Fruits, dried (raisins, apricots, mangoes, cranberries, etc.)'
  );

UPDATE product_types SET category_id = (SELECT id FROM product_categories WHERE name = 'Grains, Beans & Pasta')
WHERE category_id = (SELECT id FROM product_categories WHERE name = 'Pantry')
  AND name IN (
    'Breadcrumbs (commercial)',
    'Cereal (cook before eating (oatmeal, etc.))',
    'Cereal (ready-to-eat)',
    'Croutons',
    'Dry stuffing mix (commercially packaged)',
    'Granola',
    'Grits (boxed)',
    'Polenta (shelf-stable)',
    'Potatoes (instant)'
  );

UPDATE product_types SET category_id = (SELECT id FROM product_categories WHERE name = 'Herbs & Spices')
WHERE category_id = (SELECT id FROM product_categories WHERE name = 'Pantry')
  AND name IN (
    'Black pepper (cracked, dried, commercially bottled or purchased in bulk)',
    'Black pepper (ground, dried, commercially bottled or purchased in bulk)',
    'Cajun seasoning blend (ground, dried, commercially bottled or purchased in bulk)',
    'Cinnamon (ground, dried, commercially bottled or purchased in bulk)',
    'Cumin (ground, dried, commercially bottled or purchased in bulk, opened or unopened)',
    'Garlic powder (dried, commercially bottled or purchased in bulk)',
    'Mustard (dried, ground)',
    'Nutmeg (ground, dried, commercially bottled or purchased in bulk)',
    'Onion powder (dried, commercially bottled or purchased in bulk)',
    'Salt (table, plain, or iodized)'
  );

UPDATE product_types SET category_id = (SELECT id FROM product_categories WHERE name = 'Nuts & Seeds')
WHERE category_id = (SELECT id FROM product_categories WHERE name = 'Pantry')
  AND name IN (
    'Almond butter',
    'Almonds (no shell)',
    'Almonds (shell)',
    'Cashew butter',
    'Cashews (no shell)',
    'Chia seeds',
    'Edamame (salted, dry roasted, out of pod)',
    'Flaxseed (ground)',
    'Flaxseed (whole seed)',
    'Macadamias (no shell)',
    'Nuts (jars or cans)',
    'Peanut butter (commercial)',
    'Peanut butter (commercially produced, containing hydrogenated fat or other stabilizers)',
    'Peanut butter (natural)',
    'Peanuts (no shell)',
    'Peanuts (shell)',
    'Pecans (chopped)',
    'Pecans (no shell)',
    'Pecans (shell)',
    'Pine nuts',
    'Pistachios (shell or no shell)',
    'Pumpkin seeds (raw, in-shell)',
    'Pumpkin seeds (raw, no shell)',
    'Pumpkin seeds (roasted, in-shell)',
    'Pumpkin seeds (roasted, no-shell)',
    'Roasted nuts (peanuts, cashews, almonds)',
    'Sesame seeds',
    'Sunflower seeds (raw, unsalted, no shell)',
    'Sunflower seeds (roasted, no shell)',
    'Walnuts (shell or no shell)'
  );

UPDATE product_types SET category_id = (SELECT id FROM product_categories WHERE name = 'Sauces & Condiments')
WHERE category_id = (SELECT id FROM product_categories WHERE name = 'Pantry')
  AND name IN (
    'Bacon bits (imitation)',
    'Soup mixes (dry bouillon)'
  );

UPDATE product_types SET category_id = (SELECT id FROM product_categories WHERE name = 'Snacks & Sweets')
WHERE category_id = (SELECT id FROM product_categories WHERE name = 'Pantry')
  AND name IN (
    'Cereal or granola bars',
    'Chocolate (bars, candy)',
    'Chocolate spread',
    'Crackers',
    'Graham cracker/animal cracker',
    'Gummy (fruit) snacks',
    'Marshmallows',
    'Popcorn (commercially popped in bags)',
    'Popcorn (dry kernels in jar)',
    'Popcorn (microwave packets)',
    'Pork rinds',
    'Potato chips',
    'Pretzels',
    'Sweets (hard candy, toffee)',
    'Toaster pastries'
  );

UPDATE product_types SET category_id = (SELECT id FROM product_categories WHERE name = 'Vegetables')
WHERE category_id = (SELECT id FROM product_categories WHERE name = 'Pantry')
  AND name IN (
    'Mushrooms (dried)'
  );

-- Food already saved follows its type, so none is left in the deleted Pantry category.
UPDATE items AS i SET category_id = t.category_id
FROM product_types AS t
WHERE i.product_type_id = t.id
  AND i.category_id = (SELECT id FROM product_categories WHERE name = 'Pantry');

-- Only if nothing is left in it, e.g. a type someone added by hand.
UPDATE product_categories SET deleted_at = now()
WHERE name = 'Pantry' AND deleted_at IS NULL
  AND NOT EXISTS (
    SELECT 1 FROM product_types t
    WHERE t.category_id = product_categories.id AND t.deleted_at IS NULL
  );
