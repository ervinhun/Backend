-- V10__item_subcategory.sql
-- What the user calls the food within its type, such as "Gouda" for a hard cheese. Optional free text:
-- it doesn't change how long the food keeps.

ALTER TABLE items ADD COLUMN subcategory TEXT;
