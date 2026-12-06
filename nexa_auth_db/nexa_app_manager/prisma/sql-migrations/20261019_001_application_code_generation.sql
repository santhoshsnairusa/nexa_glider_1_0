-- Application code generation: {COMPANY}-{TYPE}-{SEQUENCE}. Additive; existing applications and their codes are untouched.

CREATE TABLE IF NOT EXISTS nexa_app_manager."ApplicationType" (
    "id" TEXT NOT NULL,
    "code" TEXT NOT NULL,
    "name" TEXT NOT NULL,
    "shortCode" TEXT NOT NULL,
    "isActive" BOOLEAN NOT NULL DEFAULT true,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "ApplicationType_pkey" PRIMARY KEY ("id"),
    CONSTRAINT "ApplicationType_shortCode_format" CHECK ("shortCode" ~ '^[A-Z0-9]{2,5}$')
);
CREATE UNIQUE INDEX IF NOT EXISTS "ApplicationType_code_key" ON nexa_app_manager."ApplicationType"("code");
CREATE UNIQUE INDEX IF NOT EXISTS "ApplicationType_shortCode_key" ON nexa_app_manager."ApplicationType"("shortCode");

-- Existing Application.type values become lookup rows; a short code is only added when the row is missing.
INSERT INTO nexa_app_manager."ApplicationType" ("id", "code", "name", "shortCode") VALUES
    ('apptype-project', 'PROJECT', 'Project', 'PRJ'),
    ('apptype-product', 'PRODUCT', 'Product', 'PRD'),
    ('apptype-implementation', 'IMPLEMENTATION', 'Implementation', 'IMP'),
    ('apptype-poc', 'POC', 'Proof of Concept', 'POC'),
    ('apptype-pilot', 'PILOT', 'Pilot', 'PLT'),
    ('apptype-customer-solution', 'CUSTOMER_SOLUTION', 'Customer Solution', 'CSL'),
    ('apptype-internal', 'INTERNAL', 'Internal', 'INT'),
    ('apptype-demo', 'DEMO', 'Demo', 'DEM'),
    ('apptype-support', 'SUPPORT', 'Support', 'SUP'),
    ('apptype-other', 'OTHER', 'Other', 'OTH')
ON CONFLICT ("code") DO NOTHING;

-- One counter row per company and type. It only ever increases, so a code is never issued twice.
CREATE TABLE IF NOT EXISTS nexa_app_manager."ApplicationCodeSequence" (
    "companyCode" TEXT NOT NULL,
    "typeCode" TEXT NOT NULL,
    "lastValue" INTEGER NOT NULL DEFAULT 0,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "ApplicationCodeSequence_pkey" PRIMARY KEY ("companyCode", "typeCode"),
    CONSTRAINT "ApplicationCodeSequence_lastValue_check" CHECK ("lastValue" >= 0)
);

CREATE OR REPLACE FUNCTION nexa_app_manager.application_code_sequence_guard() RETURNS trigger AS $$
BEGIN
    IF NEW."lastValue" < OLD."lastValue" THEN
        RAISE EXCEPTION 'ApplicationCodeSequence cannot move backwards (%, %)', OLD."companyCode", OLD."typeCode";
    END IF;
    NEW."updatedAt" = CURRENT_TIMESTAMP;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS "ApplicationCodeSequence_guard" ON nexa_app_manager."ApplicationCodeSequence";
CREATE TRIGGER "ApplicationCodeSequence_guard"
    BEFORE UPDATE ON nexa_app_manager."ApplicationCodeSequence"
    FOR EACH ROW EXECUTE FUNCTION nexa_app_manager.application_code_sequence_guard();

-- The application code is read-only once registered.
CREATE OR REPLACE FUNCTION nexa_app_manager.application_code_immutable() RETURNS trigger AS $$
BEGIN
    IF NEW."code" IS DISTINCT FROM OLD."code" THEN
        RAISE EXCEPTION 'Application code is read-only after registration';
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS "Application_code_immutable" ON nexa_app_manager."Application";
CREATE TRIGGER "Application_code_immutable"
    BEFORE UPDATE OF "code" ON nexa_app_manager."Application"
    FOR EACH ROW EXECUTE FUNCTION nexa_app_manager.application_code_immutable();
