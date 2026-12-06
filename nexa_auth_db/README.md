# Nexa Authentication and Application Database Assets

This folder owns database material for both application modules:

- `nexa_auth/`: NexaAuth Prisma schema, migrations, and seed logic.
- `nexa_app_manager/`: Application Manager Prisma schema and additive SQL migrations.
- `scripts/db-setup.mjs`: legacy App Manager setup helper; its paths assume the old project layout.
- `init-schemas.sql`: creates the `nexa_auth` and `nexa_app_manager` schemas.
- `seed_application_lookups.sql`: inserts missing application categories, application types, and initiative types without overwriting existing values.
- `create_bootstrap_admin.sql`: bootstrap SQL for initial administrator setup.
- `provision_databases.sh`: legacy Linux provisioning helper; it uses `--accept-data-loss` and assumes the old project layout.

No database migrations or seed operations are run automatically by the React build.
From the project root, run `update_database.bat` on Windows or `bash update_database.sh` on Linux to apply the lookup seed to a running `nexa-db` container. Set `NEXA_DB_CONTAINER` to use a different container. Existing NexaAuth lookup tables are required; these scripts do not create or migrate schemas.

## Historical Migrations

These files are retained unchanged to preserve migration history. Review them and obtain approval before applying them to a database.

Auth migrations under `nexa_auth/prisma/migrations/`:

- `20261016_auth_version`: adds the user authentication version field.
- `20261017_lookup_master_data`: adds lookup categories, values, and translations.
- `20261018_user_types_scoped_roles`: adds user types, tenants, and scoped role assignments.

App Manager migrations under `nexa_app_manager/prisma/sql-migrations/`:

- `20261013_001_catalog_platform.sql`: adds catalog platform tables and fields.
- `20261013_002_catalog_constraints_backfill.sql`: adds catalog constraints and backfills.
- `20261014_001_package_features_csv.sql`: adds package feature CSV storage.
- `20261015_001_feature_matrix_fields.sql`: adds feature and package matrix fields and backfills inclusion status.
- `20261019_001_application_code_generation.sql`: adds application code types, sequences, and guards.
- `20261129_001_application_lookup_ids.sql`: adds nullable application lookup identifiers.
