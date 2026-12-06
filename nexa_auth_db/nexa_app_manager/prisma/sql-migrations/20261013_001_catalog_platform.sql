-- ============================================================================
-- 20261013_001_catalog_platform -- additive schema changes (generated via prisma migrate diff)
-- Equivalent to running `npx prisma db push` with the updated schema.prisma.
-- ============================================================================
-- AlterTable
ALTER TABLE "Application" ADD COLUMN     "allowSelfSubscribe" BOOLEAN NOT NULL DEFAULT true,
ADD COLUMN     "category" TEXT,
ADD COLUMN     "documentationLinks" JSONB,
ADD COLUMN     "isPubliclyVisible" BOOLEAN NOT NULL DEFAULT false,
ADD COLUMN     "overview" TEXT,
ADD COLUMN     "publicationStatus" TEXT NOT NULL DEFAULT 'DRAFT',
ADD COLUMN     "publishedAt" TIMESTAMPTZ(3),
ADD COLUMN     "screenshots" JSONB,
ADD COLUMN     "shortDescription" TEXT;

-- AlterTable
ALTER TABLE "ApplicationRelease" ADD COLUMN     "environment" TEXT NOT NULL DEFAULT 'PRODUCTION',
ADD COLUMN     "isPublic" BOOLEAN NOT NULL DEFAULT false;

-- AlterTable
ALTER TABLE "ApplicationFeature" ADD COLUMN     "parentFeatureId" TEXT,
ADD COLUMN     "referencedApplicationId" TEXT,
ADD COLUMN     "saleMode" TEXT NOT NULL DEFAULT 'INCLUDED',
ADD COLUMN     "status" TEXT NOT NULL DEFAULT 'ACTIVE';

-- AlterTable
ALTER TABLE "ApplicationPackage" ADD COLUMN     "publicationStatus" TEXT NOT NULL DEFAULT 'DRAFT',
ADD COLUMN     "publishedAt" TIMESTAMPTZ(3),
ADD COLUMN     "tier" TEXT NOT NULL DEFAULT 'CUSTOM';

-- AlterTable
ALTER TABLE "PackagePublication" ADD COLUMN     "changeNote" TEXT,
ADD COLUMN     "status" TEXT NOT NULL DEFAULT 'PUBLISHED',
ADD COLUMN     "unpublishedAt" TIMESTAMPTZ(3);

-- AlterTable
ALTER TABLE "ApplicationSubscription" ADD COLUMN     "approvalStatus" TEXT NOT NULL DEFAULT 'NOT_REQUIRED',
ADD COLUMN     "paymentStatus" TEXT NOT NULL DEFAULT 'NOT_REQUIRED',
ADD COLUMN     "pricingBreakdown" JSONB,
ADD COLUMN     "renewalDate" TIMESTAMPTZ(3),
ADD COLUMN     "subscriberUserId" TEXT,
ADD COLUMN     "trialEndsAt" TIMESTAMPTZ(3),
ADD COLUMN     "userCount" INTEGER;

-- CreateTable
CREATE TABLE "application_services" (
    "id" UUID NOT NULL,
    "applicationId" TEXT,
    "serviceCode" TEXT NOT NULL,
    "serviceName" TEXT NOT NULL,
    "description" TEXT,
    "category" TEXT NOT NULL DEFAULT 'TECHNICAL_SUPPORT',
    "deliveryMode" TEXT NOT NULL DEFAULT 'REMOTE',
    "pricingModel" TEXT NOT NULL DEFAULT 'ONE_TIME',
    "basePrice" DECIMAL(12,2) NOT NULL DEFAULT 0,
    "currency" TEXT NOT NULL DEFAULT 'USD',
    "billingUnit" TEXT NOT NULL DEFAULT 'ONE_TIME',
    "estimatedDuration" TEXT,
    "availability" TEXT NOT NULL DEFAULT 'ANY',
    "status" TEXT NOT NULL DEFAULT 'DRAFT',
    "isPubliclyVisible" BOOLEAN NOT NULL DEFAULT true,
    "displayOrder" INTEGER NOT NULL DEFAULT 0,
    "createdAt" TIMESTAMPTZ(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMPTZ(3) NOT NULL,

    CONSTRAINT "application_services_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "package_items" (
    "id" UUID NOT NULL,
    "packageId" TEXT NOT NULL,
    "itemType" TEXT NOT NULL,
    "featureId" TEXT,
    "bundledApplicationId" TEXT,
    "serviceId" UUID,
    "parentItemId" UUID,
    "inclusionMode" TEXT,
    "isOptional" BOOLEAN NOT NULL DEFAULT false,
    "monthlyPriceOverride" DECIMAL(12,2),
    "annualPriceOverride" DECIMAL(12,2),
    "oneTimePriceOverride" DECIMAL(12,2),
    "limitValue" DECIMAL(12,2),
    "limitUnit" TEXT,
    "displayValue" TEXT,
    "userLimit" INTEGER,
    "displayOrder" INTEGER NOT NULL DEFAULT 0,
    "createdAt" TIMESTAMPTZ(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMPTZ(3) NOT NULL,

    CONSTRAINT "package_items_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "catalog_prices" (
    "id" UUID NOT NULL,
    "entityType" TEXT NOT NULL,
    "featureId" TEXT,
    "applicationId" TEXT,
    "serviceId" UUID,
    "currency" TEXT NOT NULL DEFAULT 'USD',
    "pricingModel" TEXT NOT NULL DEFAULT 'FLAT_RATE',
    "monthlyPrice" DECIMAL(12,2),
    "annualPrice" DECIMAL(12,2),
    "oneTimePrice" DECIMAL(12,2),
    "effectiveFrom" TIMESTAMPTZ(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "effectiveUntil" TIMESTAMPTZ(3),
    "createdBy" TEXT NOT NULL DEFAULT 'system',
    "createdAt" TIMESTAMPTZ(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "catalog_prices_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "subscription_items" (
    "id" UUID NOT NULL,
    "subscriptionId" TEXT NOT NULL,
    "itemType" TEXT NOT NULL,
    "referenceId" TEXT NOT NULL,
    "packageItemId" TEXT,
    "itemName" TEXT NOT NULL,
    "source" TEXT NOT NULL DEFAULT 'PACKAGE',
    "isOptional" BOOLEAN NOT NULL DEFAULT false,
    "quantity" INTEGER NOT NULL DEFAULT 1,
    "unitPrice" DECIMAL(12,2) NOT NULL DEFAULT 0,
    "recurringTotal" DECIMAL(12,2) NOT NULL DEFAULT 0,
    "oneTimeTotal" DECIMAL(12,2) NOT NULL DEFAULT 0,
    "billingCycle" TEXT NOT NULL DEFAULT 'MONTHLY',
    "status" TEXT NOT NULL DEFAULT 'ACTIVE',
    "snapshot" JSONB,
    "createdAt" TIMESTAMPTZ(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "subscription_items_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "subscription_entitlements" (
    "id" UUID NOT NULL,
    "subscriptionId" TEXT NOT NULL,
    "subscriptionItemId" UUID,
    "applicationId" TEXT NOT NULL,
    "featureId" TEXT,
    "featureCode" TEXT,
    "scope" TEXT NOT NULL,
    "source" TEXT NOT NULL DEFAULT 'PACKAGE',
    "limitValue" DECIMAL(12,2),
    "limitUnit" TEXT,
    "isActive" BOOLEAN NOT NULL DEFAULT false,
    "createdAt" TIMESTAMPTZ(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "subscription_entitlements_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "service_orders" (
    "id" UUID NOT NULL,
    "subscriptionId" TEXT,
    "tenantId" TEXT NOT NULL,
    "serviceId" UUID NOT NULL,
    "orderedByUserId" TEXT NOT NULL,
    "serviceName" TEXT NOT NULL,
    "pricingModel" TEXT NOT NULL,
    "isIncluded" BOOLEAN NOT NULL DEFAULT false,
    "quantity" INTEGER NOT NULL DEFAULT 1,
    "unitPrice" DECIMAL(12,2) NOT NULL DEFAULT 0,
    "totalPrice" DECIMAL(12,2) NOT NULL DEFAULT 0,
    "currency" TEXT NOT NULL DEFAULT 'USD',
    "status" TEXT NOT NULL DEFAULT 'PENDING',
    "fulfillmentStatus" TEXT NOT NULL DEFAULT 'NOT_STARTED',
    "createdAt" TIMESTAMPTZ(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMPTZ(3) NOT NULL,

    CONSTRAINT "service_orders_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "service_fulfillment" (
    "id" UUID NOT NULL,
    "serviceOrderId" UUID NOT NULL,
    "status" TEXT NOT NULL,
    "notes" TEXT,
    "updatedBy" TEXT NOT NULL,
    "createdAt" TIMESTAMPTZ(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "service_fulfillment_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "catalog_audit_logs" (
    "id" UUID NOT NULL,
    "actorId" TEXT NOT NULL,
    "tenantId" TEXT,
    "action" TEXT NOT NULL,
    "entityType" TEXT NOT NULL,
    "entityId" TEXT NOT NULL,
    "details" JSONB,
    "createdAt" TIMESTAMPTZ(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "catalog_audit_logs_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE INDEX "application_services_applicationId_idx" ON "application_services"("applicationId");

-- CreateIndex
CREATE INDEX "application_services_serviceCode_idx" ON "application_services"("serviceCode");

-- CreateIndex
CREATE INDEX "package_items_packageId_idx" ON "package_items"("packageId");

-- CreateIndex
CREATE INDEX "package_items_featureId_idx" ON "package_items"("featureId");

-- CreateIndex
CREATE INDEX "package_items_bundledApplicationId_idx" ON "package_items"("bundledApplicationId");

-- CreateIndex
CREATE INDEX "package_items_serviceId_idx" ON "package_items"("serviceId");

-- CreateIndex
CREATE INDEX "package_items_parentItemId_idx" ON "package_items"("parentItemId");

-- CreateIndex
CREATE INDEX "catalog_prices_entityType_featureId_idx" ON "catalog_prices"("entityType", "featureId");

-- CreateIndex
CREATE INDEX "catalog_prices_entityType_applicationId_idx" ON "catalog_prices"("entityType", "applicationId");

-- CreateIndex
CREATE INDEX "catalog_prices_entityType_serviceId_idx" ON "catalog_prices"("entityType", "serviceId");

-- CreateIndex
CREATE INDEX "subscription_items_subscriptionId_idx" ON "subscription_items"("subscriptionId");

-- CreateIndex
CREATE INDEX "subscription_entitlements_subscriptionId_idx" ON "subscription_entitlements"("subscriptionId");

-- CreateIndex
CREATE INDEX "subscription_entitlements_applicationId_featureCode_idx" ON "subscription_entitlements"("applicationId", "featureCode");

-- CreateIndex
CREATE INDEX "service_orders_tenantId_idx" ON "service_orders"("tenantId");

-- CreateIndex
CREATE INDEX "service_orders_subscriptionId_idx" ON "service_orders"("subscriptionId");

-- CreateIndex
CREATE INDEX "service_fulfillment_serviceOrderId_idx" ON "service_fulfillment"("serviceOrderId");

-- CreateIndex
CREATE INDEX "catalog_audit_logs_entityType_entityId_idx" ON "catalog_audit_logs"("entityType", "entityId");

-- CreateIndex
CREATE INDEX "catalog_audit_logs_actorId_idx" ON "catalog_audit_logs"("actorId");

-- CreateIndex
CREATE INDEX "ApplicationFeature_parentFeatureId_idx" ON "ApplicationFeature"("parentFeatureId");

-- AddForeignKey
ALTER TABLE "ApplicationFeature" ADD CONSTRAINT "ApplicationFeature_parentFeatureId_fkey" FOREIGN KEY ("parentFeatureId") REFERENCES "ApplicationFeature"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "ApplicationFeature" ADD CONSTRAINT "ApplicationFeature_referencedApplicationId_fkey" FOREIGN KEY ("referencedApplicationId") REFERENCES "Application"("id") ON DELETE SET NULL ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "application_services" ADD CONSTRAINT "application_services_applicationId_fkey" FOREIGN KEY ("applicationId") REFERENCES "Application"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "package_items" ADD CONSTRAINT "package_items_packageId_fkey" FOREIGN KEY ("packageId") REFERENCES "ApplicationPackage"("id") ON DELETE CASCADE ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "package_items" ADD CONSTRAINT "package_items_featureId_fkey" FOREIGN KEY ("featureId") REFERENCES "ApplicationFeature"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "package_items" ADD CONSTRAINT "package_items_bundledApplicationId_fkey" FOREIGN KEY ("bundledApplicationId") REFERENCES "Application"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "package_items" ADD CONSTRAINT "package_items_serviceId_fkey" FOREIGN KEY ("serviceId") REFERENCES "application_services"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "package_items" ADD CONSTRAINT "package_items_parentItemId_fkey" FOREIGN KEY ("parentItemId") REFERENCES "package_items"("id") ON DELETE CASCADE ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "catalog_prices" ADD CONSTRAINT "catalog_prices_featureId_fkey" FOREIGN KEY ("featureId") REFERENCES "ApplicationFeature"("id") ON DELETE CASCADE ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "catalog_prices" ADD CONSTRAINT "catalog_prices_applicationId_fkey" FOREIGN KEY ("applicationId") REFERENCES "Application"("id") ON DELETE CASCADE ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "catalog_prices" ADD CONSTRAINT "catalog_prices_serviceId_fkey" FOREIGN KEY ("serviceId") REFERENCES "application_services"("id") ON DELETE CASCADE ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "subscription_items" ADD CONSTRAINT "subscription_items_subscriptionId_fkey" FOREIGN KEY ("subscriptionId") REFERENCES "ApplicationSubscription"("id") ON DELETE CASCADE ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "subscription_entitlements" ADD CONSTRAINT "subscription_entitlements_subscriptionId_fkey" FOREIGN KEY ("subscriptionId") REFERENCES "ApplicationSubscription"("id") ON DELETE CASCADE ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "service_orders" ADD CONSTRAINT "service_orders_subscriptionId_fkey" FOREIGN KEY ("subscriptionId") REFERENCES "ApplicationSubscription"("id") ON DELETE SET NULL ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "service_orders" ADD CONSTRAINT "service_orders_serviceId_fkey" FOREIGN KEY ("serviceId") REFERENCES "application_services"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "service_fulfillment" ADD CONSTRAINT "service_fulfillment_serviceOrderId_fkey" FOREIGN KEY ("serviceOrderId") REFERENCES "service_orders"("id") ON DELETE CASCADE ON UPDATE CASCADE;


