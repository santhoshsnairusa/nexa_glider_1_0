ALTER TABLE nexa_app_manager."ApplicationPackage"
ADD COLUMN IF NOT EXISTS "featuresCsv" TEXT NOT NULL DEFAULT '';