# Backend

FridgeFriend's backend API — authentication, fridges/containers, items, sharing, scanning and notifications.

Part of the [FridgeFriend](https://github.com/ervinhun/FridgeFriend) project. See that repo for the overall product plan, roadmap and tech stack; this repo covers only the backend.

## Getting started

1. Copy `.env.example` to `.env` and fill it in — it holds the database connection string, and optionally the Google/Apple client ids that enable `POST /api/auth/external`.
2. Run with Docker:

   ```sh
   docker compose up --build
   ```

   or run the API directly:

   ```sh
   dotnet run --project Api
   ```

## Database migrations

Migrations live in [`db/migrations/`](db/migrations/) as versioned Flyway scripts (`V1__xxx.sql`, `V2__xxx.sql`, ...).

- **Local**: `docker compose up --build` runs them automatically — the `flyway` service migrates the local `db` container before `api` starts.
- **Production**: copy `.env.production.example` to `.env.production`, fill in the production database's connection info, then run:

  ```sh
  docker compose -f docker-compose.production.yml --env-file .env.production run --rm flyway
  ```

  This targets whatever `DB_URL` points at (e.g. a NeonDB connection string) instead of a local container — nothing else in `docker-compose.production.yml` is started.

  The CD pipeline runs these migrations itself before every deploy, so this is only needed by hand.

## Release pipeline

`CI` → `Release Gates` → `CD`, each started when the one before it finishes (`workflow_run`):

| Push to | Release Gates | CD |
|---|---|---|
| `development` | builds the real image, migrates a throw-away Postgres, runs the image and checks [`scripts/e2e-facts.sh`](scripts/e2e-facts.sh) (including a sign-up); then migrates the **staging** Neon database, deploys to `fridgefriend-api-staging` and checks the facts there (read-only) | — |
| `main` | the same image + facts check | tags a release, migrates the **production** Neon database, deploys to `fridgefriend-api` and checks the facts there (read-only) |

`workflow_run` workflows run from the copy on the default branch (`main`), so changes to them take effect once they reach `main`.

Run the facts against any running API: `bash scripts/e2e-facts.sh http://localhost:5092` (add `WRITE=1` only for a throw-away database).

### One-time setup

1. Two Neon databases (staging and production), in `us-east-2`.
2. Two Fly apps, with their secrets:

   ```sh
   fly apps create fridgefriend-api && fly apps create fridgefriend-api-staging
   fly secrets set -a fridgefriend-api "ConnectionStrings__DefaultConnection=Host=...;Database=...;Username=...;Password=...;SSL Mode=Require" "Jwt__Secret=$(openssl rand -base64 48)"
   # the same for fridgefriend-api-staging, with the staging database and a different secret
   ```

3. GitHub repository secrets (Settings → Secrets and variables → Actions):

   | Secret | Value |
   |---|---|
   | `FLY_API_TOKEN` | `fly tokens create org` |
   | `STAGING_DB_URL`, `PRODUCTION_DB_URL` | Neon JDBC URL, `jdbc:postgresql://<host>/<db>?sslmode=require` |
   | `STAGING_DB_USER`, `PRODUCTION_DB_USER` | database user |
   | `STAGING_DB_PASSWORD`, `PRODUCTION_DB_PASSWORD` | database password |

4. Optional: protect the `production` environment (Settings → Environments) to require an approval before migrating and deploying.

## Barcode databases

The app scans a barcode against a per-country SQLite file it downloads. `GET /api/barcode-databases` lists the countries (name, product count, size in bytes, when the file was built; from the `barcode_databases` table) and `GET /api/barcode-databases/{code}/download` sends the file. Both need a signed-in user and are rate limited per user and per IP (`RateLimiting:BarcodeDatabase`). The API reads the files from `BarcodeDatabases:Directory` (`/data/barcode-dbs` in Docker, mounted read-only from `./barcode-dbs`); a country is offered when it has a table row **and** an `XX.db` file.

Build the files from the [Open Food Facts](https://world.openfoodfacts.org/data) JSONL dump (`openfoodfacts-products.jsonl.gz`) and record them in the database the API uses:

```bash
dotnet run --project Tools/BarcodeDbBuilder -c Release -- --out barcode-dbs \
  --db "Host=localhost;Port=5432;Database=...;Username=...;Password=..." \
  --dump ../openfoodfacts-products.jsonl.gz [--countries HU,AT]
```

`--db` defaults to the env var `ConnectionStrings__DefaultConnection`. Without `--dump` nothing is built; the files already in `--out` are just (re)registered. `--limit N` is a quick test run: it writes to `barcode-dbs-sample` and registers nothing, so it cannot replace served files.

One pass over the dump writes `products(code, name, quantity, product_type)` per country in `BarcodeCountries` (Europe), skipping products without a name or an 8 to 14 digit barcode, and countries that end up with no products (check the printed counts: a country with none usually means the Open Food Facts tag differs from `BarcodeCountries`). `product_type` is a product type **name** (FoodKeeper), not an id, because ids differ between databases; the app looks it up in `/api/product-types`. The mapping is `Tools/BarcodeDbBuilder/category-map.json` (Open Food Facts category tag to type name, only where it is clearly right; a test checks every name exists). Each file is written as `XX.db.tmp` and renamed when finished, so a rebuild never serves a half built file. The data is ODbL: keep the attribution the app shows, and share derived databases under the same licence.

**Deployment:** `docker-compose.yml` mounts `./barcode-dbs`. `fly.toml` does not: before releasing, create a Fly volume, mount it at `/data/barcode-dbs`, set `BarcodeDatabases__Directory` to that path, copy the built files onto it and run the builder (or `--out` register-only) against the production database. Until then the list is empty there.

## Deleted data

Deleting an item, container, fridge or fridge member only sets `deleted_at`. `DataPurgeWorker` removes those rows for good once they are older than `Retention__PurgeAfterDays` (default 30, the period the privacy policy promises): 30 seconds after the API starts, then every 24 hours while it stays up. Fly machines that stop when idle therefore purge on each start. Several instances are safe: a Postgres advisory lock lets only one purge at a time. A phone that syncs an item the server no longer knows, last changed before the cutoff, gets 410 Gone, so an item purged while the phone was offline doesn't come back.

## OpenAPI document

Every build writes [`openapi/FridgeFriend.json`](openapi/FridgeFriend.json). The app generates its API client from it with `swagger_parser`, so commit it with any change to an endpoint or DTO. If a PR's copy is out of date, CI commits the rebuilt file to the PR branch, so pull before pushing again. Each operation id is the controller action's name (`Login` → `AuthClient.login`), so action names must be unique across controllers — the build fails otherwise.

## Project structure

| Project | Contents |
|---|---|
| [`Api/`](Api/) | ASP.NET Core entry point: controllers, middleware, startup |
| [`Tools/BarcodeDbBuilder/`](Tools/BarcodeDbBuilder/) | Command line tool that builds the barcode databases from the Open Food Facts dump |
| [`BusinessLogic/`](BusinessLogic/) | Services, DTOs, validators, mappers |
| [`DataAccess/`](DataAccess/) | Entities and repositories |
| [`Tests/`](Tests/) | Unit/integration tests, mirroring the three projects above |

## Tech stack

- C# / .NET 10
- PostgreSQL, Flyway migrations
- Docker
- Sentry (monitoring)
