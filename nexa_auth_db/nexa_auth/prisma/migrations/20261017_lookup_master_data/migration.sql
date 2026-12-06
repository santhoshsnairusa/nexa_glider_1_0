-- Additive only: creates lookup tables, does not touch existing tables or data.
CREATE TABLE IF NOT EXISTS "LookupCategory" (
    "id" UUID NOT NULL,
    "code" TEXT NOT NULL,
    "name" TEXT NOT NULL,
    "description" TEXT,
    "isSystem" BOOLEAN NOT NULL DEFAULT false,
    "isActive" BOOLEAN NOT NULL DEFAULT true,
    "sortOrder" INTEGER NOT NULL DEFAULT 0,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL,

    CONSTRAINT "LookupCategory_pkey" PRIMARY KEY ("id")
);

CREATE TABLE IF NOT EXISTS "LookupValue" (
    "id" UUID NOT NULL,
    "categoryId" UUID NOT NULL,
    "code" TEXT NOT NULL,
    "displayName" TEXT NOT NULL,
    "description" TEXT,
    "sortOrder" INTEGER NOT NULL DEFAULT 0,
    "isDefault" BOOLEAN NOT NULL DEFAULT false,
    "isSystem" BOOLEAN NOT NULL DEFAULT false,
    "isActive" BOOLEAN NOT NULL DEFAULT true,
    "metadata" JSONB,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL,

    CONSTRAINT "LookupValue_pkey" PRIMARY KEY ("id")
);

CREATE TABLE IF NOT EXISTS "LookupTranslation" (
    "id" UUID NOT NULL,
    "lookupValueId" UUID NOT NULL,
    "languageCode" TEXT NOT NULL,
    "displayName" TEXT NOT NULL,
    "description" TEXT,

    CONSTRAINT "LookupTranslation_pkey" PRIMARY KEY ("id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "LookupCategory_code_key" ON "LookupCategory"("code");
CREATE INDEX IF NOT EXISTS "LookupValue_categoryId_sortOrder_idx" ON "LookupValue"("categoryId", "sortOrder");
CREATE UNIQUE INDEX IF NOT EXISTS "LookupValue_categoryId_code_key" ON "LookupValue"("categoryId", "code");
CREATE UNIQUE INDEX IF NOT EXISTS "LookupTranslation_lookupValueId_languageCode_key" ON "LookupTranslation"("lookupValueId", "languageCode");

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'LookupValue_categoryId_fkey') THEN
        ALTER TABLE "LookupValue" ADD CONSTRAINT "LookupValue_categoryId_fkey"
            FOREIGN KEY ("categoryId") REFERENCES "LookupCategory"("id") ON DELETE CASCADE ON UPDATE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'LookupTranslation_lookupValueId_fkey') THEN
        ALTER TABLE "LookupTranslation" ADD CONSTRAINT "LookupTranslation_lookupValueId_fkey"
            FOREIGN KEY ("lookupValueId") REFERENCES "LookupValue"("id") ON DELETE CASCADE ON UPDATE CASCADE;
    END IF;
END $$;
