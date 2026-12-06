// Purpose: Seed identity applications, roles, master data, and an optional bootstrap administrator.
// Warning: This copied script imports modules from the old layout; review before running it.
import { PrismaClient } from '@prisma/client';
import bcrypt from 'bcryptjs';
import { generateNexAwareUserNumber } from '../src/lib/auth/user-number';
import { hasSeedFailures, seedMasterData } from '../src/lib/master-data/seeder';

const prisma = new PrismaClient();

async function main() {
    console.log('Start seeding...');

    const app = await prisma.application.upsert({
        where: { applicationCode: 'NEX-IDENTITY' },
        update: {},
        create: {
            applicationCode: 'NEX-IDENTITY',
            applicationName: 'NexAware Identity',
            description: 'Centralized Identity and Access Management',
            status: 'ACTIVE',
        }
    });

    const appManagerApp = await prisma.application.upsert({
        where: { applicationCode: 'NEX-APPMANGR' },
        update: { status: 'ACTIVE', applicationUrl: 'https://apps.nexawaretech.com/admin/apps' },
        create: {
            applicationCode: 'NEX-APPMANGR',
            applicationName: 'Nexa Application Manager',
            description: 'Administrative terminal for applications, subscriptions, and tenant access.',
            applicationUrl: 'https://apps.nexawaretech.com/admin/apps',
            status: 'ACTIVE',
        }
    });

    const roles = [
        { code: 'SUPER_ADMIN', name: 'Super Administrator', description: 'Full system access', isSystemRole: true },
        { code: 'ADMIN', name: 'Administrator', description: 'Administrative access', isSystemRole: true },
        { code: 'USER', name: 'Standard User', description: 'Basic application user', isSystemRole: true }
    ];

    for (const role of roles) {
        await prisma.role.upsert({
            where: {
                applicationId_code: {
                    applicationId: app.id,
                    code: role.code
                }
            },
            update: {},
            create: {
                applicationId: app.id,
                code: role.code,
                name: role.name,
                description: role.description,
                isSystemRole: role.isSystemRole
            }
        });
    }

    const report = await seedMasterData(prisma, console, app.id);
    console.table(report);
    if (hasSeedFailures(report)) {
        throw new Error('Master data seeding finished with failures; see log above.');
    }

    const adminEmail = process.env.BOOTSTRAP_ADMIN_EMAIL?.trim().toLowerCase();
    const adminPassword = process.env.BOOTSTRAP_ADMIN_PASSWORD;
    if (Boolean(adminEmail) !== Boolean(adminPassword)) {
        throw new Error('Set both BOOTSTRAP_ADMIN_EMAIL and BOOTSTRAP_ADMIN_PASSWORD to bootstrap an administrator.');
    }

    if (adminEmail && adminPassword) {
        const adminRole = await prisma.role.findUniqueOrThrow({
            where: {
                applicationId_code: {
                    applicationId: app.id,
                    code: 'SUPER_ADMIN',
                },
            },
        });
        const passwordHash = await bcrypt.hash(adminPassword, 10);
        const user = await prisma.user.upsert({
            where: { email: adminEmail },
            update: { passwordHash, status: 'ACTIVE' },
            create: {
                userNumber: generateNexAwareUserNumber(),
                email: adminEmail,
                passwordHash,
                firstName: 'Nexaware',
                lastName: 'Administrator',
                displayName: 'Nexaware Administrator',
                status: 'ACTIVE',
                emailVerified: new Date(),
            },
        });

        const platformAdminRole = await prisma.role.findUniqueOrThrow({
            where: {
                applicationId_code: {
                    applicationId: app.id,
                    code: 'PLATFORM_SUPER_ADMIN',
                },
            },
        });

        await prisma.userRoleAssignment.upsert({
            where: {
                id: '00000000-0000-4000-8000-000000000001',
            },
            update: {
                userId: user.id,
                roleId: platformAdminRole.id,
                scopeType: 'PLATFORM',
                tenantId: null,
                subscriptionId: null,
                applicationId: null,
                assignedBy: user.id,
                effectiveAt: new Date(),
                status: 'ACTIVE',
                revokedAt: null,
                revokedBy: null,
                reason: 'Initial platform administrator bootstrap',
            },
            create: {
                id: '00000000-0000-4000-8000-000000000001',
                userId: user.id,
                roleId: platformAdminRole.id,
                scopeType: 'PLATFORM',
                tenantId: null,
                subscriptionId: null,
                applicationId: null,
                assignedBy: user.id,
                effectiveAt: new Date(),
                status: 'ACTIVE',
                reason: 'Initial platform administrator bootstrap',
            },
        });

        await prisma.userRole.upsert({
            where: {
                userId_applicationId_roleId: {
                    userId: user.id,
                    applicationId: app.id,
                    roleId: adminRole.id,
                },
            },
            update: {},
            create: {
                userId: user.id,
                applicationId: app.id,
                roleId: adminRole.id,
            },
        });
        await prisma.userApplicationAccess.upsert({
            where: {
                userId_applicationId: {
                    userId: user.id,
                    applicationId: app.id,
                },
            },
            update: { status: 'ACTIVE', grantedAt: new Date() },
            create: {
                userId: user.id,
                applicationId: app.id,
                status: 'ACTIVE',
                grantedAt: new Date(),
            },
        });

        await prisma.userApplicationAccess.upsert({
            where: {
                userId_applicationId: {
                    userId: user.id,
                    applicationId: appManagerApp.id,
                },
            },
            update: { status: 'ACTIVE', grantedAt: new Date() },
            create: {
                userId: user.id,
                applicationId: appManagerApp.id,
                status: 'ACTIVE',
                grantedAt: new Date(),
            },
        });

        console.log(`Bootstrapped Super Admin account: ${adminEmail}`);
    } else {
        console.log('Seeded the identity application and system roles.');
    }
}

main()
    .then(async () => {
        await prisma.$disconnect();
    })
    .catch(async (error) => {
        console.error(error);
        await prisma.$disconnect();
        process.exit(1);
    });
