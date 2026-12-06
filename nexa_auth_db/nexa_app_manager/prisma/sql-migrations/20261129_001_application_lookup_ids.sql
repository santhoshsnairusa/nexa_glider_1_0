-- Application lookup IDs: additive, nullable identifiers for NexaAuth lookup values.
-- Existing applications remain unchanged; no foreign keys cross module boundaries.

ALTER TABLE nexa_app_manager."Application"
    ADD COLUMN IF NOT EXISTS "applicationCategoryId" TEXT,
    ADD COLUMN IF NOT EXISTS "applicationTypeId" TEXT,
    ADD COLUMN IF NOT EXISTS "initiativeTypeId" TEXT;
