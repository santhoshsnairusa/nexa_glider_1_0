// Purpose: Seed the App Manager registry, including identity apps and sample products.
// Warning: This copied seed mutates database data and should be reviewed before running it.
import { PrismaClient } from '@prisma/client';

const prisma = new PrismaClient();

async function main() {
    console.log('Seeding Nexa Application Manager Database...');

    // Upsert Identity Platform Application
    const authApp = await prisma.application.upsert({
        where: { code: 'NEX-IDENTITY' },
        update: {},
        create: {
            code: 'NEX-IDENTITY',
            name: 'NexaAuth Identity',
            description: 'The core platform handling users, identities, and authorization.',
            url: 'http://localhost:3000',
            status: 'ACTIVE',
            ownerId: 'system-admin',
            createdBy: 'system-seed',
            updatedBy: 'system-seed',
            currentVersion: '1.0.0',
        },
    });

    // Upsert App Manager Application itself
    const appManagerApp = await prisma.application.upsert({
        where: { code: 'NEX-APPMANGR' },
        update: {},
        create: {
            code: 'NEX-APPMANGR',
            name: 'Nexa Application Manager',
            description: 'Administrative terminal orchestrating the platform application suite.',
            url: 'http://localhost:3003',
            status: 'ACTIVE',
            ownerId: 'system-admin',
            createdBy: 'system-seed',
            updatedBy: 'system-seed',
            currentVersion: '1.0.0',
        },
    });

    const sampleProducts = [
        {
            code: 'SAMPLE-GLIDER',
            name: 'Nexa Glider',
            category: 'Operations',
            description: 'Plan projects, coordinate teams, and keep complex work moving with a clear operational workspace.',
            version: '2.4.0',
            monthlyPrice: 29,
            annualPrice: 290,
        },
        {
            code: 'SAMPLE-DOCS',
            name: 'NexaDocs',
            category: 'Document Management',
            description: 'Organize business documents, automate review flows, and keep important files easy to find.',
            version: '1.8.0',
            monthlyPrice: 15,
            annualPrice: 150,
        },
        {
            code: 'SAMPLE-TIME',
            name: 'NexaTime',
            category: 'Workforce',
            description: 'Track time, manage timesheets, and give teams a reliable view of hours and approvals.',
            version: '1.3.0',
            monthlyPrice: 9,
            annualPrice: 90,
        },
    ];

    const sampleApplications: Record<string, { id: string; code: string; name: string; description: string | null; shortDescription: string | null; logo: string | null }> = {};

    for (const sample of sampleProducts) {
        const application = await prisma.application.upsert({
            where: { code: sample.code },
            update: {
                name: sample.name,
                description: sample.description,
                shortDescription: sample.description,
                category: sample.category,
                type: 'PRODUCT',
                status: 'ACTIVE',
                publicationStatus: 'PUBLISHED',
                isPubliclyVisible: true,
                allowSelfSubscribe: true,
                currentVersion: sample.version,
                releaseDate: new Date('2026-01-15T00:00:00.000Z'),
                updatedBy: 'sample-seed',
            },
            create: {
                code: sample.code,
                name: sample.name,
                description: sample.description,
                shortDescription: sample.description,
                category: sample.category,
                type: 'PRODUCT',
                status: 'ACTIVE',
                publicationStatus: 'PUBLISHED',
                isPubliclyVisible: true,
                allowSelfSubscribe: true,
                currentVersion: sample.version,
                releaseDate: new Date('2026-01-15T00:00:00.000Z'),
                ownerId: 'system-admin',
                createdBy: 'sample-seed',
                updatedBy: 'sample-seed',
            },
        });

        sampleApplications[sample.code] = application;

        await prisma.applicationRelease.upsert({
            where: {
                applicationId_version: {
                    applicationId: application.id,
                    version: sample.version,
                },
            },
            update: {
                status: 'RELEASED',
                environment: 'PRODUCTION',
                isPublic: true,
                actualReleaseDate: new Date('2026-01-15T00:00:00.000Z'),
                releaseNotes: 'Public sample release.',
            },
            create: {
                applicationId: application.id,
                version: sample.version,
                status: 'RELEASED',
                environment: 'PRODUCTION',
                isPublic: true,
                actualReleaseDate: new Date('2026-01-15T00:00:00.000Z'),
                releaseNotes: 'Public sample release.',
                createdByUserId: 'sample-seed',
            },
        });
    }

    const planTiers = [
        { tier: 'BASIC', multiplier: 1, maximumUsers: 10, trialDays: 14, shortDescription: 'The essentials for a growing team.' },
        { tier: 'ADVANCED', multiplier: 2, maximumUsers: 50, trialDays: 14, shortDescription: 'More capacity and tools for connected teams.' },
        { tier: 'PREMIUM', multiplier: 4, maximumUsers: 200, trialDays: 14, shortDescription: 'Advanced capabilities for scaling organizations.', isHighlighted: true },
        { tier: 'ENTERPRISE', multiplier: 8, maximumUsers: 1000, trialDays: 30, shortDescription: 'Broad control and capacity for large organizations.' },
        { tier: 'CUSTOM', multiplier: 0, maximumUsers: 0, trialDays: 0, shortDescription: 'A package configured around your requirements.' },
    ];

    const bundlePlans: Record<string, Record<string, Array<{ code: string; optional: boolean; monthlyPrice: number; annualPrice: number }>>> = {
        'SAMPLE-GLIDER': {
            ADVANCED: [{ code: 'SAMPLE-DOCS', optional: true, monthlyPrice: 8, annualPrice: 80 }],
            PREMIUM: [{ code: 'SAMPLE-DOCS', optional: false, monthlyPrice: 0, annualPrice: 0 }],
            ENTERPRISE: [
                { code: 'SAMPLE-DOCS', optional: false, monthlyPrice: 0, annualPrice: 0 },
                { code: 'SAMPLE-TIME', optional: false, monthlyPrice: 0, annualPrice: 0 },
            ],
        },
        'SAMPLE-DOCS': {
            PREMIUM: [{ code: 'SAMPLE-TIME', optional: true, monthlyPrice: 6, annualPrice: 60 }],
        },
    };

    for (const sample of sampleProducts) {
        const application = sampleApplications[sample.code];
        const packages = [];

        for (const [index, plan] of planTiers.entries()) {
            const isCustom = plan.tier === 'CUSTOM';
            const monthlyPrice = isCustom ? null : sample.monthlyPrice * plan.multiplier;
            const annualPrice = isCustom ? null : sample.annualPrice * plan.multiplier;
            const packageData = {
                packageName: plan.tier === 'CUSTOM' ? 'Custom' : `${plan.tier.charAt(0)}${plan.tier.slice(1).toLowerCase()}`,
                description: `Sample public ${plan.tier} plan for ${sample.name}.`,
                shortDescription: plan.shortDescription,
                displayOrder: index + 1,
                isHighlighted: Boolean(plan.isHighlighted),
                maximumUsers: plan.maximumUsers,
                trialDays: plan.trialDays,
                status: 'ACTIVE',
                price: monthlyPrice,
                monthlyPrice,
                annualPrice,
                currency: 'USD',
                billingCycle: 'MONTHLY',
                pricingModel: isCustom ? 'CUSTOM' : 'FLAT_RATE',
                annualDiscountPercent: isCustom ? 0 : 17,
                minimumSeats: 1,
                tier: plan.tier,
                publicationStatus: 'PUBLISHED',
                publishedAt: new Date('2026-01-15T00:00:00.000Z'),
            };
            const applicationPackage = await prisma.applicationPackage.upsert({
                where: {
                    applicationId_packageCode: {
                        applicationId: application.id,
                        packageCode: plan.tier,
                    },
                },
                update: packageData,
                create: {
                    applicationId: application.id,
                    packageCode: plan.tier,
                    ...packageData,
                },
            });
            packages.push(applicationPackage);

            const bundleConfigs = bundlePlans[sample.code]?.[plan.tier] || [];
            for (const [bundleIndex, bundleConfig] of bundleConfigs.entries()) {
                const bundledApplication = sampleApplications[bundleConfig.code];
                if (!bundledApplication) continue;

                const existingItem = await prisma.packageItem.findFirst({
                    where: { packageId: applicationPackage.id, bundledApplicationId: bundledApplication.id },
                });
                const itemData = {
                    itemType: 'APPLICATION',
                    inclusionMode: 'FULL_APPLICATION',
                    isOptional: bundleConfig.optional,
                    monthlyPriceOverride: bundleConfig.monthlyPrice,
                    annualPriceOverride: bundleConfig.annualPrice,
                    displayOrder: bundleIndex + 1,
                };
                if (existingItem) {
                    await prisma.packageItem.update({ where: { id: existingItem.id }, data: itemData });
                } else {
                    await prisma.packageItem.create({
                        data: {
                            packageId: applicationPackage.id,
                            bundledApplicationId: bundledApplication.id,
                            ...itemData,
                        },
                    });
                }
            }
        }

        const packageItems = await prisma.packageItem.findMany({
            where: { packageId: { in: packages.map((item) => item.id) } },
            include: { bundledApplication: { select: { id: true, code: true, name: true } } },
            orderBy: { displayOrder: 'asc' },
        });
        const snapshotPackages = packages.map((applicationPackage) => {
            const isCustom = applicationPackage.tier === 'CUSTOM';
            const items = packageItems.filter((item) => item.packageId === applicationPackage.id);
            return {
                id: applicationPackage.id,
                code: applicationPackage.packageCode,
                name: applicationPackage.packageName,
                tier: applicationPackage.tier,
                description: applicationPackage.description,
                shortDescription: applicationPackage.shortDescription,
                displayOrder: applicationPackage.displayOrder,
                isHighlighted: applicationPackage.isHighlighted,
                maximumUsers: applicationPackage.maximumUsers,
                minimumSeats: applicationPackage.minimumSeats,
                trialDays: applicationPackage.trialDays,
                monthlyPrice: isCustom ? null : Number(applicationPackage.monthlyPrice || 0),
                annualPrice: isCustom ? null : Number(applicationPackage.annualPrice || 0),
                annualDiscountPercent: applicationPackage.annualDiscountPercent,
                pricingModel: applicationPackage.pricingModel,
                currency: applicationPackage.currency || 'USD',
                items: items.map((item) => ({
                    id: item.id,
                    itemType: item.itemType,
                    refId: item.bundledApplicationId,
                    name: item.bundledApplication?.name || 'Bundled application',
                    description: null,
                    isOptional: item.isOptional,
                    inclusionMode: item.inclusionMode,
                    application: item.bundledApplication,
                    monthlyPrice: Number(item.monthlyPriceOverride || 0),
                    annualPrice: Number(item.annualPriceOverride || 0),
                    displayOrder: item.displayOrder,
                })),
                entitlements: [],
            };
        });

        const currentPublication = await prisma.packagePublication.findFirst({
            where: { applicationId: application.id, isCurrent: true },
            orderBy: { version: 'desc' },
        });
        const currentSnapshot = currentPublication?.snapshotData as { packages?: Array<{ tier?: string; items?: unknown[] }> } | undefined;
        const hasCurrentSampleShape = currentSnapshot?.packages?.length === snapshotPackages.length
            && currentSnapshot.packages.every((pkg) => pkg.tier && Array.isArray(pkg.items));

        if (!hasCurrentSampleShape) {
            const latestPublication = await prisma.packagePublication.findFirst({
                where: { applicationId: application.id },
                orderBy: { version: 'desc' },
            });
            await prisma.$transaction([
                prisma.packagePublication.updateMany({
                    where: { applicationId: application.id, isCurrent: true },
                    data: { isCurrent: false, status: 'SUPERSEDED' },
                }),
                prisma.packagePublication.create({
                    data: {
                        applicationId: application.id,
                        version: (latestPublication?.version || 0) + 1,
                        publishedBy: 'sample-seed',
                        isCurrent: true,
                        snapshotData: {
                            schemaVersion: 2,
                            application: {
                                id: application.id,
                                code: application.code,
                                name: application.name,
                                description: application.description,
                                shortDescription: application.shortDescription,
                                logo: application.logo,
                            },
                            categories: [],
                            features: [],
                            packages: snapshotPackages,
                        },
                    },
                }),
            ]);
        }

        console.log('Provisioned public sample application:', application.code);
    }

    console.log('Successfully provisioned default applications:', authApp.code, appManagerApp.code);
}

main()
    .catch((e) => {
        console.error('Error during seeding:', e);
        process.exit(1);
    })
    .finally(async () => {
        await prisma.$disconnect();
    });
