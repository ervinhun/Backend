-- V20__barcode_databases.sql
-- The per-country barcode databases the API offers for download (GET /api/barcode-databases).
-- Written by Tools/BarcodeDbBuilder when it builds a country's SQLite file, so the app can show how many
-- products it has, how big the download is and when it was built before the user decides to download it.
-- The file itself lives in BarcodeDatabases:Directory, not here.

CREATE TABLE barcode_databases (
    code           TEXT PRIMARY KEY CHECK (code ~ '^[A-Z]{2}$'),  -- ISO 3166-1 alpha-2
    product_count  INT NOT NULL CHECK (product_count >= 0),
    size_bytes     BIGINT NOT NULL CHECK (size_bytes >= 0),
    updated_at     TIMESTAMPTZ NOT NULL DEFAULT now()             -- when the file was last built
);
