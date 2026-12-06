using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Security.Claims;
using NexaService.Api.Authorization;
using NexaService.Api.Controllers;
using NexaService.Application.Features.Apps;
using NexaService.Infrastructure;
using NexaService.Infrastructure.Persistence.Apps;
using NexaService.Infrastructure.Persistence.Auth;

namespace NexaService.IntegrationTests;

public class ApplicationUserScopeTests
{
    [Fact]
    public void Apps_admin_authorization_accepts_application_admin_only_with_matching_scope_and_access()
    {
        Assert.True(AppsAdminAuthorization.IsAuthorized(
            new[] { "APPLICATION_ADMIN" },
            new[] { new AppsAdminRole("APPLICATION_ADMIN", "APPLICATION", "app-1") },
            "app-1",
            true));

        Assert.False(AppsAdminAuthorization.IsAuthorized(
            new[] { "APPLICATION_ADMIN" },
            new[] { new AppsAdminRole("APPLICATION_ADMIN", "APPLICATION", "app-2") },
            "app-1",
            true));

        Assert.False(AppsAdminAuthorization.IsAuthorized(
            new[] { "APPLICATION_ADMIN" },
            new[] { new AppsAdminRole("APPLICATION_ADMIN", "APPLICATION", "app-1") },
            "app-1",
            false));

        // Subscriber roles must not be treated as application admin
        Assert.False(AppsAdminAuthorization.IsAuthorized(
            new[] { "SUBSCRIPTION_ADMIN" },
            new[] { new AppsAdminRole("SUBSCRIPTION_ADMIN", "SUBSCRIPTION", "app-1") },
            "app-1",
            true));
    }

    [Fact]
    public async Task Platform_admin_sees_only_nexa_users_app_admins_and_subscribers_and_rejects_unauthorized_ids()
    {
        var nexaUser = Guid.NewGuid().ToString();
        var appAdmin = Guid.NewGuid().ToString();
        var subscriber = Guid.NewGuid().ToString();
        var guestUser = Guid.NewGuid().ToString();

        var appsRepo = new FakeAppManagementRepo("app-1", existingUsers: new[] { nexaUser });
        var authRepo = new FakeAuthScopeRepo
        {
            ActorScope = new ActorApplicationScopeDto(ApplicationAdminScopeKind.PlatformAdmin, Array.Empty<string>(), new[] { "app-1" }),
            PlatformEligible = new HashSet<string>(StringComparer.Ordinal) { nexaUser, appAdmin, subscriber },
            Profiles = new Dictionary<string, SelectableApplicationUserDto>(StringComparer.Ordinal)
            {
                [nexaUser] = new(nexaUser, "NEX-1", "nexa@nexaware.test", "Nexa User", "Nexa", "User", "ACTIVE"),
                [appAdmin] = new(appAdmin, "NEX-2", "appadmin@tenant.test", "App Admin", "App", "Admin", "ACTIVE"),
                [subscriber] = new(subscriber, "NEX-3", "subscriber@tenant.test", "Subscriber User", "Sub", "User", "ACTIVE"),
                [guestUser] = new(guestUser, "NEX-4", "guest@external.test", "Guest User", "Guest", "User", "ACTIVE")
            }
        };

        var command = new ApplicationManagementCommand(appsRepo, authRepo);

        var eligible = await command.SearchEligibleUsersAsync(nexaUser, new[] { "PLATFORM_SUPER_ADMIN" }, "app-1", null, 1, 25, CancellationToken.None);
        Assert.Null(eligible.ErrorCode);
        Assert.Equal(3, eligible.Data!.TotalCount);
        Assert.DoesNotContain(eligible.Data.Items, item => item.Id == guestUser);

        // Unauthorized guest user must be rejected without saving application changes
        var rejected = await command.UpdateApplicationAsync(
            nexaUser,
            new[] { "PLATFORM_SUPER_ADMIN" },
            "app-1",
            new UpdateApplicationRequest(Name: "Should Not Persist", UserIds: new[] { nexaUser, guestUser }),
            CancellationToken.None);
        Assert.Equal("UNAUTHORIZED_APPLICATION_USER_SELECTION", rejected.ErrorCode);
        Assert.False(appsRepo.UpdateCalled);

        // Valid selection persists atomically and is returned on reopen
        var saved = await command.UpdateApplicationAsync(
            nexaUser,
            new[] { "PLATFORM_SUPER_ADMIN" },
            "app-1",
            new UpdateApplicationRequest(Name: "Updated App", UserIds: new[] { appAdmin, subscriber }),
            CancellationToken.None);
        Assert.Null(saved.ErrorCode);
        Assert.Equal("Updated App", saved.Data!.Name);
        Assert.True(appsRepo.UpdateCalled);

        var reopened = await command.ListScopedUsersAsync(nexaUser, new[] { "PLATFORM_SUPER_ADMIN" }, "app-1", CancellationToken.None);
        Assert.Null(reopened.ErrorCode);
        Assert.Equal(new[] { appAdmin, subscriber }.Order(), reopened.Data!.Select(u => u.NexaAuthUserId).Order());
    }

    [Fact]
    public async Task Application_admin_is_isolated_to_current_application_and_tenant_and_preserves_other_tenants()
    {
        var tenantA = Guid.NewGuid().ToString();
        var tenantB = Guid.NewGuid().ToString();
        var appAdminA = Guid.NewGuid().ToString();
        var tenantAUser1 = Guid.NewGuid().ToString();
        var tenantAUser2 = Guid.NewGuid().ToString();
        var tenantBUser = Guid.NewGuid().ToString();
        var nexaAdmin = Guid.NewGuid().ToString();

        // Existing associations include users from Nexa, Tenant A, and Tenant B
        var appsRepo = new FakeAppManagementRepo(
            "app-1",
            existingUsers: new[] { nexaAdmin, tenantAUser1, tenantBUser },
            subscriptions: new[]
            {
                new ApplicationActiveSubscriptionSummary("sub-a", tenantA, tenantAUser1),
                new ApplicationActiveSubscriptionSummary("sub-b", tenantB, tenantBUser)
            });

        var authRepo = new FakeAuthScopeRepo
        {
            ActorScope = new ActorApplicationScopeDto(ApplicationAdminScopeKind.ApplicationAdmin, new[] { tenantA }, new[] { "app-1" }),
            AppAdminEligible = new HashSet<string>(StringComparer.Ordinal) { appAdminA, tenantAUser1, tenantAUser2 },
            Profiles = new Dictionary<string, SelectableApplicationUserDto>(StringComparer.Ordinal)
            {
                [appAdminA] = new(appAdminA, "NEX-10", "admin.a@tenant-a.test", "Tenant A Admin", "TenantA", "Admin", "ACTIVE"),
                [tenantAUser1] = new(tenantAUser1, "NEX-11", "user1@tenant-a.test", "Tenant A User 1", "User", "One", "ACTIVE"),
                [tenantAUser2] = new(tenantAUser2, "NEX-12", "user2@tenant-a.test", "Tenant A User 2", "User", "Two", "ACTIVE"),
                [tenantBUser] = new(tenantBUser, "NEX-13", "user@tenant-b.test", "Tenant B User", "User", "B", "ACTIVE"),
                [nexaAdmin] = new(nexaAdmin, "NEX-14", "nexa@nexaware.test", "Nexa Admin", "Nexa", "Admin", "ACTIVE")
            }
        };

        var command = new ApplicationManagementCommand(appsRepo, authRepo);

        // Existing user list hides Tenant B and Nexa Admin from Tenant A Application Admin
        var initialList = await command.ListScopedUsersAsync(appAdminA, new[] { "APPLICATION_ADMIN" }, "app-1", CancellationToken.None);
        Assert.Null(initialList.ErrorCode);
        Assert.Equal(new[] { tenantAUser1 }, initialList.Data!.Select(u => u.NexaAuthUserId).ToArray());

        // Attempting to add Tenant B user is rejected
        var crossTenantAttempt = await command.UpdateApplicationAsync(
            appAdminA,
            new[] { "APPLICATION_ADMIN" },
            "app-1",
            new UpdateApplicationRequest(Name: "Cross Tenant Attempt", UserIds: new[] { tenantAUser1, tenantBUser }),
            CancellationToken.None);
        Assert.Equal("UNAUTHORIZED_APPLICATION_USER_SELECTION", crossTenantAttempt.ErrorCode);
        Assert.False(appsRepo.UpdateCalled);

        // Updating Tenant A selection removes tenantAUser1 and adds tenantAUser2 without removing Tenant B or Nexa rows
        var updated = await command.UpdateApplicationAsync(
            appAdminA,
            new[] { "APPLICATION_ADMIN" },
            "app-1",
            new UpdateApplicationRequest(Name: "Tenant A Edit", UserIds: new[] { tenantAUser2 }),
            CancellationToken.None);
        Assert.Null(updated.ErrorCode);
        Assert.Contains(nexaAdmin, appsRepo.StoredUserIds);
        Assert.Contains(tenantBUser, appsRepo.StoredUserIds);
        Assert.Contains(tenantAUser2, appsRepo.StoredUserIds);
        Assert.DoesNotContain(tenantAUser1, appsRepo.StoredUserIds);

        // Reopening shows only the persisted Tenant A selection
        var reopened = await command.ListScopedUsersAsync(appAdminA, new[] { "APPLICATION_ADMIN" }, "app-1", CancellationToken.None);
        Assert.Equal(new[] { tenantAUser2 }, reopened.Data!.Select(u => u.NexaAuthUserId).ToArray());
    }

    [Fact]
    public async Task Subscriber_without_application_admin_role_is_denied()
    {
        var subscriberId = Guid.NewGuid().ToString();
        var appsRepo = new FakeAppManagementRepo("app-1", existingUsers: Array.Empty<string>());
        var authRepo = new FakeAuthScopeRepo
        {
            ActorScope = new ActorApplicationScopeDto(ApplicationAdminScopeKind.None, Array.Empty<string>(), new[] { "app-1" })
        };

        var command = new ApplicationManagementCommand(appsRepo, authRepo);

        var search = await command.SearchEligibleUsersAsync(subscriberId, new[] { "USER" }, "app-1", null, 1, 25, CancellationToken.None);
        var update = await command.UpdateApplicationAsync(subscriberId, new[] { "USER" }, "app-1", new UpdateApplicationRequest(Name: "Denied"), CancellationToken.None);

        Assert.Equal("FORBIDDEN", search.ErrorCode);
        Assert.Equal("FORBIDDEN", update.ErrorCode);
    }

    [LookupDatabaseFact]
    public async Task Postgres_scoped_search_atomic_update_and_tenant_isolation_roll_back_cleanly()
    {
        var rawUrl = Environment.GetEnvironmentVariable("NEXA_LOOKUP_TEST_DATABASE_URL");
        var configuration = new ConfigurationManager();
        configuration["Database:Auth:ConnectionString"] = rawUrl;
        configuration["Database:Apps:ConnectionString"] = rawUrl;

        var authConn = DependencyInjection.ResolveConnectionString(configuration, "Database:Auth:ConnectionString", "NEXA_LOOKUP_TEST_DATABASE_URL", "nexa_auth");
        var appsConn = DependencyInjection.ResolveConnectionString(configuration, "Database:Apps:ConnectionString", "NEXA_LOOKUP_TEST_DATABASE_URL", "nexa_app_manager");

        await using var authDb = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseNpgsql(authConn).Options);
        await using var appsDb = new AppsDbContext(new DbContextOptionsBuilder<AppsDbContext>().UseNpgsql(appsConn).Options);

        await using var authTx = await authDb.Database.BeginTransactionAsync();
        await using var appsTx = await appsDb.Database.BeginTransactionAsync();

        try
        {
            var now = DateTime.UtcNow;
            var suffix = Guid.NewGuid().ToString("N")[..8];

            // Look up USER_TYPE values and roles
            var userTypeCatId = await authDb.LookupCategories.Where(c => c.Code == "USER_TYPE").Select(c => c.Id).SingleAsync();
            var nexaTypeId = await authDb.LookupValues.Where(v => v.CategoryId == userTypeCatId && v.Code == "NEXA_USER").Select(v => v.Id).SingleAsync();
            var subscriberTypeId = await authDb.LookupValues.Where(v => v.CategoryId == userTypeCatId && v.Code == "SUBSCRIBER").Select(v => v.Id).SingleAsync();
            var tenantUserTypeId = await authDb.LookupValues.Where(v => v.CategoryId == userTypeCatId && v.Code == "TENANT_USER").Select(v => v.Id).SingleAsync();
            var guestTypeId = await authDb.LookupValues.Where(v => v.CategoryId == userTypeCatId && v.Code == "GUEST").Select(v => v.Id).SingleAsync();

            var platformAdminRoleId = await authDb.Roles.Where(r => r.Code == "PLATFORM_SUPER_ADMIN" && r.Scope == "PLATFORM").Select(r => r.Id).FirstAsync();
            var appAdminRoleId = await authDb.Roles.Where(r => r.Code == "APPLICATION_ADMIN" && r.Scope == "APPLICATION").Select(r => r.Id).FirstAsync();
            var appUserRoleId = await authDb.Roles.Where(r => r.Code == "APPLICATION_USER" && r.Scope == "APPLICATION").Select(r => r.Id).FirstAsync();

            var appCode = $"NEX-TST-{suffix.ToUpperInvariant()}";
            var appId = Guid.NewGuid().ToString();
            var authAppId = Guid.NewGuid().ToString();
            var packageId = Guid.NewGuid().ToString();

            // Create matching AuthApplication and AppApplication
            authDb.Applications.Add(new AuthApplication
            {
                Id = authAppId, ApplicationCode = appCode, ApplicationName = $"Scope Test App {suffix}",
                Status = "ACTIVE", CreatedAt = now, UpdatedAt = now
            });

            var platformAdminId = Guid.NewGuid().ToString();
            var nexaUserId = Guid.NewGuid().ToString();
            var tenantAAdminId = Guid.NewGuid().ToString();
            var tenantASubscriberId = Guid.NewGuid().ToString();
            var tenantAAppUserId = Guid.NewGuid().ToString();
            var tenantAOtherAppUserId = Guid.NewGuid().ToString();
            var tenantBUserId = Guid.NewGuid().ToString();
            var guestUserId = Guid.NewGuid().ToString();

            var tenantAId = Guid.NewGuid();
            var tenantBId = Guid.NewGuid();

            authDb.Tenants.AddRange(
                new Tenant { Id = tenantAId, Code = $"TA-{suffix}", Name = $"Tenant A {suffix}", Status = "ACTIVE", CreatedAt = now, UpdatedAt = now },
                new Tenant { Id = tenantBId, Code = $"TB-{suffix}", Name = $"Tenant B {suffix}", Status = "ACTIVE", CreatedAt = now, UpdatedAt = now });

            authDb.Users.AddRange(
                NewUser(platformAdminId, $"NEX-PA-{suffix}", $"pa.{suffix}@nexa.test", "Platform", "Admin", nexaTypeId, now),
                NewUser(nexaUserId, $"NEX-NU-{suffix}", $"nexa.{suffix}@nexa.test", "Nexa", "Member", nexaTypeId, now),
                NewUser(tenantAAdminId, $"NEX-AA-{suffix}", $"appadmin.{suffix}@tenanta.test", "TenantA", "AppAdmin", tenantUserTypeId, now),
                NewUser(tenantASubscriberId, $"NEX-SB-{suffix}", $"subscriber.{suffix}@tenanta.test", "TenantA", "Subscriber", subscriberTypeId, now),
                NewUser(tenantAAppUserId, $"NEX-AU-{suffix}", $"appuser.{suffix}@tenanta.test", "TenantA", "AppUser", tenantUserTypeId, now),
                NewUser(tenantAOtherAppUserId, $"NEX-OU-{suffix}", $"other.{suffix}@tenanta.test", "TenantA", "OtherApp", tenantUserTypeId, now),
                NewUser(tenantBUserId, $"NEX-BU-{suffix}", $"tenantb.{suffix}@tenantb.test", "TenantB", "User", tenantUserTypeId, now),
                NewUser(guestUserId, $"NEX-GU-{suffix}", $"guest.{suffix}@external.test", "Guest", "External", guestTypeId, now));

            authDb.TenantUsers.AddRange(
                NewTenantUser(tenantAId, tenantAAdminId, now),
                NewTenantUser(tenantAId, tenantASubscriberId, now),
                NewTenantUser(tenantAId, tenantAAppUserId, now),
                NewTenantUser(tenantAId, tenantAOtherAppUserId, now),
                NewTenantUser(tenantBId, tenantBUserId, now));

            authDb.UserApplicationAccess.AddRange(
                NewAccess(tenantAAdminId, authAppId, now),
                NewAccess(tenantAAppUserId, authAppId, now),
                NewAccess(tenantBUserId, authAppId, now));

            authDb.UserRoleAssignments.AddRange(
                new UserRoleAssignment
                {
                    Id = Guid.NewGuid(), UserId = platformAdminId, RoleId = platformAdminRoleId,
                    ScopeType = "PLATFORM", AssignedBy = platformAdminId, EffectiveAt = now.AddMinutes(-5),
                    AssignedAt = now, Status = "ACTIVE", CreatedAt = now, UpdatedAt = now
                },
                new UserRoleAssignment
                {
                    Id = Guid.NewGuid(), UserId = tenantAAdminId, RoleId = appAdminRoleId,
                    ScopeType = "APPLICATION", TenantId = tenantAId, ApplicationId = authAppId,
                    AssignedBy = platformAdminId, EffectiveAt = now.AddMinutes(-5),
                    AssignedAt = now, Status = "ACTIVE", CreatedAt = now, UpdatedAt = now
                },
                new UserRoleAssignment
                {
                    Id = Guid.NewGuid(), UserId = tenantAAppUserId, RoleId = appUserRoleId,
                    ScopeType = "APPLICATION", TenantId = tenantAId, ApplicationId = authAppId,
                    AssignedBy = tenantAAdminId, EffectiveAt = now.AddMinutes(-5),
                    AssignedAt = now, Status = "ACTIVE", CreatedAt = now, UpdatedAt = now
                });

            await authDb.SaveChangesAsync();

            appsDb.Applications.Add(new AppApplication
            {
                Id = appId, Code = appCode, Name = $"Scope Test App {suffix}", Status = "ACTIVE",
                PublicationStatus = "DRAFT", ClientId = Guid.NewGuid().ToString(), OwnerId = platformAdminId,
                CreatedBy = platformAdminId, UpdatedBy = platformAdminId, CreatedAt = now, UpdatedAt = now,
                Type = "PROJECT", AllowSelfSubscribe = true
            });
            await appsDb.SaveChangesAsync();

            // Insert package via SQL (ApplicationPackage doesn't map all camelCase columns in AppsDbContext)
            await appsDb.Database.ExecuteSqlRawAsync("""
                INSERT INTO nexa_app_manager."ApplicationPackage"
                  ("id", "applicationId", "packageCode", "packageName", "createdAt", "updatedAt")
                VALUES ({0}, {1}, {2}, 'Test Plan', {3}, {3})
                """, packageId, appId, $"PKG-{suffix}", now);

            var subAId = Guid.NewGuid().ToString();
            var subBId = Guid.NewGuid().ToString();

            appsDb.ApplicationSubscriptions.AddRange(
                new ApplicationSubscription
                {
                    Id = subAId, ApplicationId = appId, TenantId = tenantAId.ToString(), PackageId = packageId,
                    SubscriptionStart = now.AddDays(-1), LicensedUserLimit = 10, Status = "ACTIVE",
                    SubscriberUserId = tenantASubscriberId, CreatedAt = now, UpdatedAt = now
                },
                new ApplicationSubscription
                {
                    Id = subBId, ApplicationId = appId, TenantId = tenantBId.ToString(), PackageId = packageId,
                    SubscriptionStart = now.AddDays(-1), LicensedUserLimit = 10, Status = "ACTIVE",
                    CreatedAt = now, UpdatedAt = now
                });

            appsDb.ApplicationUserAllocations.AddRange(
                new ApplicationUserAllocation
                {
                    Id = Guid.NewGuid().ToString(), ApplicationId = appId, SubscriptionId = subAId,
                    TenantId = tenantAId.ToString(), UserId = tenantAAppUserId, RoleId = appUserRoleId,
                    AllocationStart = now.AddDays(-1), ApprovalStatus = "APPROVED", AllocationStatus = "ACTIVE",
                    CreatedAt = now, UpdatedAt = now
                },
                new ApplicationUserAllocation
                {
                    Id = Guid.NewGuid().ToString(), ApplicationId = appId, SubscriptionId = subBId,
                    TenantId = tenantBId.ToString(), UserId = tenantBUserId, RoleId = appUserRoleId,
                    AllocationStart = now.AddDays(-1), ApprovalStatus = "APPROVED", AllocationStatus = "ACTIVE",
                    CreatedAt = now, UpdatedAt = now
                });

            appsDb.ApplicationUsers.AddRange(
                new ApplicationUser { Id = Guid.NewGuid().ToString(), ApplicationId = appId, NexaAuthUserId = nexaUserId, CreatedBy = platformAdminId, CreatedAt = now, UpdatedAt = now },
                new ApplicationUser { Id = Guid.NewGuid().ToString(), ApplicationId = appId, NexaAuthUserId = tenantBUserId, CreatedBy = platformAdminId, CreatedAt = now, UpdatedAt = now });

            await appsDb.SaveChangesAsync();

            var command = new ApplicationManagementCommand(
                new ApplicationManagementRepository(appsDb),
                new ApplicationUserScopeAuthRepository(authDb));

            // 1. Platform Admin search sees Nexa user, App Admin, Subscriber — NOT regular tenant user, Tenant B user, or Guest
            var platformSearch = await command.SearchEligibleUsersAsync(platformAdminId, new[] { "PLATFORM_SUPER_ADMIN" }, appId, suffix, 1, 50, CancellationToken.None);
            Assert.Null(platformSearch.ErrorCode);
            var platformIds = platformSearch.Data!.Items.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
            Assert.Contains(platformAdminId, platformIds);
            Assert.Contains(nexaUserId, platformIds);
            Assert.Contains(tenantAAdminId, platformIds);
            Assert.Contains(tenantASubscriberId, platformIds);
            Assert.DoesNotContain(tenantAAppUserId, platformIds);
            Assert.DoesNotContain(tenantAOtherAppUserId, platformIds);
            Assert.DoesNotContain(tenantBUserId, platformIds);
            Assert.DoesNotContain(guestUserId, platformIds);

            // 2. Subscriber without APPLICATION_ADMIN role is denied
            var subscriberDenied = await command.SearchEligibleUsersAsync(tenantASubscriberId, new[] { "USER" }, appId, suffix, 1, 50, CancellationToken.None);
            Assert.Equal("FORBIDDEN", subscriberDenied.ErrorCode);

            // 3. Application Admin (Tenant A) sees ONLY Tenant A users belonging to this application (tenantAAdmin, tenantASubscriber, tenantAAppUser)
            //    Excludes tenantAOtherAppUser (same tenant, not in app), tenantBUser (other tenant, in app), nexaUser, guestUser
            var appAdminSearch = await command.SearchEligibleUsersAsync(tenantAAdminId, new[] { "APPLICATION_ADMIN" }, appId, suffix, 1, 50, CancellationToken.None);
            Assert.Null(appAdminSearch.ErrorCode);
            var appAdminIds = appAdminSearch.Data!.Items.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
            Assert.Contains(tenantAAdminId, appAdminIds);
            Assert.Contains(tenantASubscriberId, appAdminIds);
            Assert.Contains(tenantAAppUserId, appAdminIds);
            Assert.DoesNotContain(tenantAOtherAppUserId, appAdminIds);
            Assert.DoesNotContain(tenantBUserId, appAdminIds);
            Assert.DoesNotContain(nexaUserId, appAdminIds);
            Assert.DoesNotContain(guestUserId, appAdminIds);

            // 4. Tenant A App Admin rejects unauthorized / cross-tenant user ID atomically
            var rejectedCrossTenant = await command.UpdateApplicationAsync(
                tenantAAdminId,
                new[] { "APPLICATION_ADMIN" },
                appId,
                new UpdateApplicationRequest(Name: "Blocked Edit", UserIds: new[] { tenantAAppUserId, tenantBUserId }),
                CancellationToken.None);
            Assert.Equal("UNAUTHORIZED_APPLICATION_USER_SELECTION", rejectedCrossTenant.ErrorCode);
            var unchangedApp = await appsDb.Applications.AsNoTracking().SingleAsync(a => a.Id == appId);
            Assert.Equal($"Scope Test App {suffix}", unchangedApp.Name);

            // 5. Tenant A App Admin saves details + Tenant A users atomically; Tenant B & Nexa rows remain intact
            var savedByAppAdmin = await command.UpdateApplicationAsync(
                tenantAAdminId,
                new[] { "APPLICATION_ADMIN" },
                appId,
                new UpdateApplicationRequest(Name: $"Updated By AppAdmin {suffix}", UserIds: new[] { tenantAAppUserId, tenantASubscriberId }),
                CancellationToken.None);
            Assert.Null(savedByAppAdmin.ErrorCode);
            Assert.Equal($"Updated By AppAdmin {suffix}", savedByAppAdmin.Data!.Name);

            var allRowsAfterAppAdmin = await appsDb.ApplicationUsers.AsNoTracking()
                .Where(u => u.ApplicationId == appId)
                .Select(u => u.NexaAuthUserId)
                .ToListAsync();
            Assert.Contains(nexaUserId, allRowsAfterAppAdmin);
            Assert.Contains(tenantBUserId, allRowsAfterAppAdmin);
            Assert.Contains(tenantAAppUserId, allRowsAfterAppAdmin);
            Assert.Contains(tenantASubscriberId, allRowsAfterAppAdmin);

            // 6. Removing tenantAAppUserId removes only the ApplicationUser row, preserving User account, access, roles, and allocation
            var removedByAppAdmin = await command.UpdateApplicationAsync(
                tenantAAdminId,
                new[] { "APPLICATION_ADMIN" },
                appId,
                new UpdateApplicationRequest(Name: $"Updated By AppAdmin {suffix}", UserIds: new[] { tenantASubscriberId }),
                CancellationToken.None);
            Assert.Null(removedByAppAdmin.ErrorCode);

            var reopenedForAppAdmin = await command.ListScopedUsersAsync(tenantAAdminId, new[] { "APPLICATION_ADMIN" }, appId, CancellationToken.None);
            Assert.Equal(new[] { tenantASubscriberId }, reopenedForAppAdmin.Data!.Select(u => u.NexaAuthUserId).ToArray());

            Assert.True(await authDb.Users.AnyAsync(u => u.Id == tenantAAppUserId && u.Status == "ACTIVE"));
            Assert.True(await authDb.UserApplicationAccess.AnyAsync(a => a.UserId == tenantAAppUserId && a.ApplicationId == authAppId && a.Status == "ACTIVE"));
            Assert.True(await authDb.UserRoleAssignments.AnyAsync(r => r.UserId == tenantAAppUserId && r.ApplicationId == authAppId && r.Status == "ACTIVE"));
            Assert.True(await appsDb.ApplicationUserAllocations.AnyAsync(a => a.UserId == tenantAAppUserId && a.ApplicationId == appId && a.AllocationStatus == "ACTIVE"));
            Assert.Equal(2, await appsDb.CatalogAuditLogs.CountAsync(l => l.EntityType == "APPLICATION" && l.EntityId == appId && l.Action == "UPDATE"));
        }
        finally
        {
            await appsTx.RollbackAsync();
            await authTx.RollbackAsync();
        }
    }

    private static User NewUser(string id, string userNumber, string email, string firstName, string lastName, Guid userTypeId, DateTime now) => new()
    {
        Id = id, UserNumber = userNumber, Email = email, FirstName = firstName, LastName = lastName,
        DisplayName = $"{firstName} {lastName}", Status = "ACTIVE", AuthVersion = 0, UserTypeId = userTypeId,
        CreatedAt = now, UpdatedAt = now
    };

    private static TenantUser NewTenantUser(Guid tenantId, string userId, DateTime now) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId, UserId = userId, Status = "ACTIVE",
        JoinedAt = now, CreatedAt = now, UpdatedAt = now
    };

    private static UserApplicationAccess NewAccess(string userId, string applicationId, DateTime now) => new()
    {
        Id = Guid.NewGuid().ToString(), UserId = userId, ApplicationId = applicationId, Status = "ACTIVE",
        GrantedAt = now, CreatedAt = now, UpdatedAt = now
    };

    private sealed class FakeAppManagementRepo : IApplicationManagementRepository
    {
        private ApplicationDetailsDto application;
        private readonly IReadOnlyCollection<ApplicationActiveSubscriptionSummary> subscriptions;
        private readonly IReadOnlyCollection<ApplicationActiveAllocationSummary> allocations;
        public List<string> StoredUserIds { get; }
        public bool UpdateCalled { get; private set; }

        public FakeAppManagementRepo(
            string applicationId,
            IEnumerable<string> existingUsers,
            IReadOnlyCollection<ApplicationActiveSubscriptionSummary>? subscriptions = null,
            IReadOnlyCollection<ApplicationActiveAllocationSummary>? allocations = null)
        {
            var now = DateTime.UtcNow;
            application = new ApplicationDetailsDto(
                applicationId, "NEX-PRJ-00001", "Initial App", null, null, null, null, "PROJECT", null,
                null, null, null, "ACTIVE", "DRAFT", false, "owner-1", "owner-1", "owner-1", now, now);
            StoredUserIds = existingUsers.ToList();
            this.subscriptions = subscriptions ?? Array.Empty<ApplicationActiveSubscriptionSummary>();
            this.allocations = allocations ?? Array.Empty<ApplicationActiveAllocationSummary>();
        }

        public Task<IReadOnlyCollection<ApplicationDetailsDto>> ListApplicationsAsync(string? search, IReadOnlyCollection<string>? allowedApplicationIds, IReadOnlyCollection<string>? allowedApplicationCodes, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<ApplicationDetailsDto>>(new[] { application });

        public Task<ApplicationDetailsDto?> GetByIdAsync(string applicationId, CancellationToken cancellationToken)
            => Task.FromResult<ApplicationDetailsDto?>(application.Id == applicationId ? application : null);

        public Task<string?> GetCodeByIdAsync(string applicationId, CancellationToken cancellationToken)
            => Task.FromResult<string?>(application.Id == applicationId ? application.Code : null);

        public Task<ApplicationScopeContextDto?> GetApplicationContextAsync(string applicationId, CancellationToken cancellationToken)
        {
            if (application.Id != applicationId) return Task.FromResult<ApplicationScopeContextDto?>(null);
            var now = DateTime.UtcNow;
            var users = StoredUserIds.Select(id => new ApplicationUserDto(Guid.NewGuid().ToString(), applicationId, id, "actor", now, now)).ToArray();
            return Task.FromResult<ApplicationScopeContextDto?>(new ApplicationScopeContextDto(application, subscriptions, allocations, users));
        }

        public Task<ApplicationDetailsDto?> UpdateWithUsersAsync(
            string applicationId,
            UpdateApplicationRequest request,
            string actorId,
            IReadOnlyCollection<string>? userIdsToAdd,
            IReadOnlyCollection<string>? userIdsToRemove,
            string? auditTenantId,
            CancellationToken cancellationToken)
        {
            UpdateCalled = true;
            application = application with
            {
                Name = request.Name ?? application.Name,
                UpdatedBy = actorId,
                UpdatedAt = DateTime.UtcNow
            };
            if (userIdsToRemove is not null)
                StoredUserIds.RemoveAll(id => userIdsToRemove.Contains(id, StringComparer.Ordinal));
            if (userIdsToAdd is not null)
            {
                foreach (var id in userIdsToAdd)
                {
                    if (!StoredUserIds.Contains(id, StringComparer.Ordinal))
                        StoredUserIds.Add(id);
                }
            }
            return Task.FromResult<ApplicationDetailsDto?>(application);
        }
    }

    private sealed class FakeAuthScopeRepo : IApplicationUserScopeAuthRepository
    {
        public ActorApplicationScopeDto ActorScope { get; set; } = new(ApplicationAdminScopeKind.None, Array.Empty<string>(), Array.Empty<string>());
        public HashSet<string> PlatformEligible { get; set; } = new(StringComparer.Ordinal);
        public HashSet<string> AppAdminEligible { get; set; } = new(StringComparer.Ordinal);
        public Dictionary<string, SelectableApplicationUserDto> Profiles { get; set; } = new(StringComparer.Ordinal);

        public Task<AdministeredApplicationsDto> GetAdministeredApplicationsAsync(string actorId, IReadOnlyCollection<string> jwtRoles, CancellationToken cancellationToken)
            => Task.FromResult(new AdministeredApplicationsDto(true, ActorScope.ScopeKind == ApplicationAdminScopeKind.PlatformAdmin, ActorScope.MatchedAuthApplicationIds, Array.Empty<string>()));

        public Task<IReadOnlyCollection<string>> ResolveApplicationAdminRoleIdsAsync(IReadOnlyCollection<string> matchedAuthApplicationIds, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<string>>(Array.Empty<string>());

        public Task<ActorApplicationScopeDto> ResolveActorScopeAsync(string actorId, IReadOnlyCollection<string> jwtRoles, string applicationId, string applicationCode, IReadOnlyCollection<string> activeSubscribedTenantIds, IReadOnlyCollection<string> actorAdminAllocationTenantIds, CancellationToken cancellationToken)
            => Task.FromResult(ActorScope);

        public Task<IReadOnlySet<string>> ResolvePlatformEligibleUserIdsAsync(IReadOnlyCollection<string> matchedAuthApplicationIds, IReadOnlyCollection<string> activeSubscribedTenantIds, IReadOnlyCollection<string> activeSubscriptionIds, IReadOnlyCollection<string> subscriberUserIds, IReadOnlyCollection<string> appAdminAllocationUserIds, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlySet<string>>(PlatformEligible);

        public Task<IReadOnlySet<string>> ResolveApplicationAdminEligibleUserIdsAsync(IReadOnlyCollection<string> matchedAuthApplicationIds, IReadOnlyCollection<string> permittedTenantIds, IReadOnlyCollection<string> activeSubscriptionIds, IReadOnlyCollection<string> subscriberUserIds, IReadOnlyCollection<string> allocatedUserIdsInPermittedTenants, IReadOnlyCollection<string> existingApplicationUserIds, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlySet<string>>(AppAdminEligible);

        public Task<PagedSelectableApplicationUsersDto> SearchUsersByIdsAsync(IReadOnlyCollection<string> allowedUserIds, string? query, int page, int pageSize, CancellationToken cancellationToken)
        {
            var matched = allowedUserIds
                .Where(Profiles.ContainsKey)
                .Select(id => Profiles[id])
                .Where(u => string.IsNullOrWhiteSpace(query) ||
                            u.Email.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            (u.DisplayName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToArray();
            return Task.FromResult(new PagedSelectableApplicationUsersDto(matched.Skip((page - 1) * pageSize).Take(pageSize).ToArray(), page, pageSize, matched.Length));
        }

        public Task<IReadOnlyDictionary<string, SelectableApplicationUserDto>> GetUsersByIdsAsync(IReadOnlyCollection<string> userIds, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyDictionary<string, SelectableApplicationUserDto>>(
                userIds.Where(Profiles.ContainsKey).ToDictionary(id => id, id => Profiles[id], StringComparer.Ordinal));
    }
}
