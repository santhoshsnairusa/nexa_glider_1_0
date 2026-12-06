#!/usr/bin/env node
/**
 * Purpose: Legacy helper for App Manager schema setup and additive SQL migrations.
 * Warning: Paths assume the old project layout; review and obtain approval before use.
 *
 * Bootstraps the nexa_app_manager schema in the shared Docker database.
 *
 * 1. `prisma db push` creates or updates all tables from prisma/schema.prisma.
 * 2. Each file in prisma/sql-migrations is applied once, through psql in the nexa-db container, and
 *    recorded in nexa_app_manager."_SqlMigration". These files add what Prisma cannot express
 *    (check constraints, triggers, application-type seed rows). They were written as deltas, so
 *    on a freshly pushed schema some ALTERs report "already exists"; those errors are expected and
 *    do not stop the remaining statements.
 * 3. Ensures central lookups (like PACKAGE_TIER in nexa_auth) are populated.
 *
 * Usage: node scripts/db-setup.mjs   (reads DATABASE_URL from nexa_app_manager/.env)
 */
import { execSync, spawnSync } from 'node:child_process';
import { readdirSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const migrationsDir = join(root, 'prisma', 'sql-migrations');
const DB_CONTAINER = process.env.DB_CONTAINER || 'nexa-db';
const SCHEMA = 'nexa_app_manager';

function psql(sql, { quiet = true } = {}) {
    const r = spawnSync(
        'docker',
        ['exec', '-i', DB_CONTAINER, 'sh', '-c',
            `psql -X ${quiet ? '-q' : ''} -At -v ON_ERROR_STOP=0 -U "$POSTGRES_USER" -d "$POSTGRES_DB"`],
        { input: sql, encoding: 'utf8' },
    );
    if (r.error) throw r.error;
    return { out: (r.stdout || '').trim(), err: (r.stderr || '').trim(), code: r.status };
}

// Wait for Postgres to accept connections.
for (let i = 0; ; i++) {
    const r = spawnSync('docker', ['exec', DB_CONTAINER, 'sh', '-c', 'pg_isready -U "$POSTGRES_USER" -d "$POSTGRES_DB"'], { encoding: 'utf8' });
    if (r.status === 0) break;
    if (i >= 30) { console.error(`[db-setup] ${DB_CONTAINER} is not ready.`); process.exit(1); }
    await new Promise((res) => setTimeout(res, 2000));
}

psql(`CREATE SCHEMA IF NOT EXISTS ${SCHEMA};`);

console.log('[db-setup] prisma db push');
execSync('npx prisma db push --skip-generate', { cwd: root, stdio: 'inherit' });

psql(`CREATE TABLE IF NOT EXISTS ${SCHEMA}."_SqlMigration" (
    "name" TEXT PRIMARY KEY,
    "appliedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP
);`);

const applied = new Set(psql(`SELECT "name" FROM ${SCHEMA}."_SqlMigration";`).out.split('\n').filter(Boolean));
const files = readdirSync(migrationsDir).filter((f) => f.endsWith('.sql')).sort();

for (const file of files) {
    if (applied.has(file)) continue;
    console.log(`[db-setup] applying ${file}`);
    const { err } = psql(readFileSync(join(migrationsDir, file), 'utf8'));
    const errors = err.split('\n').filter((l) => l.startsWith('ERROR'));
    const unexpected = errors.filter((l) => !/already exists/.test(l));
    if (unexpected.length) {
        console.error(`[db-setup] ${file} failed:\n${unexpected.join('\n')}`);
        process.exit(1);
    }
    if (errors.length) console.log(`[db-setup]   ${errors.length} "already exists" statement(s) skipped`);
    psql(`INSERT INTO ${SCHEMA}."_SqlMigration" ("name") VALUES ('${file.replace(/'/g, "''")}') ON CONFLICT DO NOTHING;`);
}

// Ensure central PACKAGE_TIER lookup values are present in nexa_auth if that schema exists
psql(`
DO $$
DECLARE
    cat_id uuid;
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'nexa_auth' AND table_name = 'LookupCategory') THEN
        INSERT INTO nexa_auth."LookupCategory" ("id", "code", "name", "description", "isSystem", "isActive", "sortOrder", "createdAt", "updatedAt")
        VALUES (gen_random_uuid(), 'PACKAGE_TIER', 'Package Tier', 'Pricing and capability tier for an application package.', true, true, 120, NOW(), NOW())
        ON CONFLICT ("code") DO UPDATE SET "name" = EXCLUDED."name"
        RETURNING "id" INTO cat_id;

        IF cat_id IS NULL THEN
            SELECT "id" INTO cat_id FROM nexa_auth."LookupCategory" WHERE "code" = 'PACKAGE_TIER';
        END IF;

        INSERT INTO nexa_auth."LookupValue" ("id", "categoryId", "code", "displayName", "description", "sortOrder", "isDefault", "isSystem", "isActive", "createdAt", "updatedAt")
        VALUES
            (gen_random_uuid(), cat_id, 'BASIC', 'Basic', 'The essentials for a growing team.', 10, false, true, true, NOW(), NOW()),
            (gen_random_uuid(), cat_id, 'ADVANCED', 'Advanced', 'More capacity and tools for connected teams.', 20, false, true, true, NOW(), NOW()),
            (gen_random_uuid(), cat_id, 'PREMIUM', 'Premium', 'Advanced capabilities for scaling organizations.', 30, false, true, true, NOW(), NOW()),
            (gen_random_uuid(), cat_id, 'ENTERPRISE', 'Enterprise', 'Broad control and capacity for large organizations.', 40, false, true, true, NOW(), NOW()),
            (gen_random_uuid(), cat_id, 'CUSTOM', 'Custom', 'A package configured around your requirements.', 50, true, true, true, NOW(), NOW())
        ON CONFLICT ("categoryId", "code") DO UPDATE SET
            "displayName" = EXCLUDED."displayName",
            "sortOrder" = EXCLUDED."sortOrder",
            "description" = EXCLUDED."description",
            "isActive" = true;
    END IF;
END $$;
`);

console.log('[db-setup] done');
