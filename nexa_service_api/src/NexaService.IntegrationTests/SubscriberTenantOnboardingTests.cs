using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NexaService.Api.Controllers;
using NexaService.Application.Features.Apps;
using NexaService.Application.Features.Auth.Commands;
using NexaService.Infrastructure;
using NexaService.Infrastructure.Persistence.Apps;
using NexaService.Infrastructure.Persistence.Auth;

namespace NexaService.IntegrationTests;

public class SubscriberTenantOnboardingTests
{
    [Fact]
    public void Onboarding_controller_enforces_authentication_and_apps_admin_approval_policy()
    {
        var controllerAuth = typeof(OnboardingController).GetCustomAttributes(typeof(AuthorizeAttribute), true);
        Assert.NotEmpty(controllerAuth);

        foreach (var methodName in new[]
        {
            nameof(OnboardingController.GetPendingApprovals),
            nameof(OnboardingController.GetApprovalHistory),
            nameof(OnboardingController.ApproveSubscriber),
            nameof(OnboardingController.RejectSubscriber),
            nameof(OnboardingController.ApproveTenant),
            nameof(OnboardingController.RejectTenant),
            nameof(OnboardingController.ApproveApplicationRequest),
            nameof(OnboardingController.RejectApplicationRequest),
        })
        {
            var method = typeof(OnboardingController).GetMethod(methodName);
            Assert.NotNull(method);
            var attr = Assert.Single(method!.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
            Assert.Equal("AppsAdminAccess", attr.Policy);
        }
    }

    [LookupDatabaseFact]
    public async Task Subscriber_tenant_approval_activation_entitlements_and_dashboard_workflow_in_postgres()
    {
        var configuration = new ConfigurationManager();
        var rawUrl = Environment.GetEnvironmentVariable("NEXA_LOOKUP_TEST_DATABASE_URL");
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
            var lookupQuery = new LookupQuery(new LookupRepository(authDb));
            var authTenants = new AuthTenantRepository(authDb);
            var onboardingRepo = new SubscriberOnboardingRepository(appsDb);
            var command = new SubscriberTenantOnboardingCommand(onboardingRepo, authTenants, lookupQuery);

            var activeUsers = await authDb.Users.AsNoTracking()
                .Where(user => user.Status == "ACTIVE")
                .OrderBy(user => user.CreatedAt)
                .Select(user => new { user.Id, user.Email })
                .Take(2)
                .ToListAsync();
            Assert.True(activeUsers.Count >= 2, "Expected at least 2 active users in nexa_auth.");

            var owner = activeUsers[0];
            var invitedUser = activeUsers[1];
            var adminId = owner.Id;

            var eligibleApps = await command.ListEligibleApplicationsAsync(CancellationToken.None);
            var appsWithPackages = eligibleApps.Where(app => app.Packages.Count > 0).Take(2).ToList();
            Assert.True(appsWithPackages.Count >= 2, "Expected at least 2 eligible active applications with active packages.");

            var appOne = appsWithPackages[0];
            var appTwo = appsWithPackages[1];

            // 1. Register Organization subscriber + initial tenant + 2 app requests -> all PENDING
            var registration = await command.RegisterSubscriberAsync(
                new RegisterSubscriberRequest(
                    "ORGANIZATION",
                    "Glider Maritime Org",
                    "Glider Maritime Ltd",
                    owner.Email,
                    "Glider Fleet Ops",
                    null,
                    new[]
                    {
                        new ApplicationSelectionRequest(appOne.Id, appOne.Packages.First().Id, null, DateTime.UtcNow.AddDays(30)),
                        new ApplicationSelectionRequest(appTwo.Id, appTwo.Packages.First().Id, null, DateTime.UtcNow.AddDays(30)),
                    }),
                owner.Id,
                CancellationToken.None);

            Assert.Null(registration.ErrorCode);
            Assert.NotNull(registration.Data?.Subscriber);
            Assert.NotNull(registration.Data?.Tenant);
            Assert.Equal("PENDING", registration.Data!.Subscriber!.Status);
            Assert.Equal("PENDING", registration.Data.Tenant!.Status);
            Assert.Equal(owner.Id, registration.Data.Tenant.OwnerUserId);
            Assert.Equal(2, registration.Data.ApplicationRequests.Count);
            Assert.All(registration.Data.ApplicationRequests, req => Assert.Equal("PENDING", req.Status));

            // Prevent duplicate subscriber registration of same type
            var duplicateSub = await command.RegisterSubscriberAsync(
                new RegisterSubscriberRequest("ORGANIZATION", "Duplicate Org", "Dup Ltd", owner.Email, "Dup Tenant", null, null),
                owner.Id,
                CancellationToken.None);
            Assert.Equal("DUPLICATE_SUBSCRIBER", duplicateSub.ErrorCode);

            // Allow existing subscriber to create an additional tenant
            var extraTenant = await command.RegisterAdditionalTenantAsync(
                new RegisterTenantRequest(registration.Data.Subscriber.Id, "Glider Secondary Tenant", null, null),
                owner.Id,
                CancellationToken.None);
            Assert.Null(extraTenant.ErrorCode);
            Assert.Equal("PENDING", extraTenant.Data!.Tenant!.Status);

            var subscriberId = registration.Data.Subscriber.Id;
            var tenantId = registration.Data.Tenant.Id;
            var reqOne = registration.Data.ApplicationRequests.First(r => r.ApplicationId == appOne.Id);
            var reqTwo = registration.Data.ApplicationRequests.First(r => r.ApplicationId == appTwo.Id);

            // Cannot approve tenant before parent subscriber is approved
            var earlyTenantApproval = await command.DecideTenantAsync(tenantId, true, "Too early", adminId, CancellationToken.None);
            Assert.Equal("SUBSCRIBER_NOT_ACTIVE", earlyTenantApproval.ErrorCode);

            // 2. Approve Subscriber -> ACTIVE; repeated approval blocked
            var approvedSub = await command.DecideSubscriberAsync(subscriberId, true, "Verified organization", adminId, CancellationToken.None);
            Assert.Null(approvedSub.ErrorCode);
            Assert.Equal("ACTIVE", approvedSub.Data!.Status);
            Assert.Equal(adminId, approvedSub.Data.ReviewedBy);

            var repeatSub = await command.DecideSubscriberAsync(subscriberId, true, "Repeat", adminId, CancellationToken.None);
            Assert.Equal("ALREADY_PROCESSED", repeatSub.ErrorCode);

            // 3. Approve Tenant -> ACTIVE; owner activated; repeated approval blocked
            var approvedTenant = await command.DecideTenantAsync(tenantId, true, "Tenant approved", adminId, CancellationToken.None);
            Assert.Null(approvedTenant.ErrorCode);
            Assert.Equal("ACTIVE", approvedTenant.Data!.Status);

            var repeatTenant = await command.DecideTenantAsync(tenantId, true, "Repeat", adminId, CancellationToken.None);
            Assert.Equal("ALREADY_PROCESSED", repeatTenant.ErrorCode);

            // 4. Individually approve App 1 and reject App 2 with comments
            var approvedAppOne = await command.ApproveApplicationRequestAsync(reqOne.Id, "Approved app 1", adminId, CancellationToken.None);
            Assert.Null(approvedAppOne.ErrorCode);
            Assert.Equal("APPROVED", approvedAppOne.Data!.Status);

            var repeatAppOne = await command.ApproveApplicationRequestAsync(reqOne.Id, "Repeat", adminId, CancellationToken.None);
            Assert.Equal("ALREADY_PROCESSED", repeatAppOne.ErrorCode);

            var rejectedAppTwo = await command.RejectApplicationRequestAsync(reqTwo.Id, "Not included in contract", adminId, CancellationToken.None);
            Assert.Null(rejectedAppTwo.ErrorCode);
            Assert.Equal("REJECTED", rejectedAppTwo.Data!.Status);

            // Verify subscription entitlements created for App 1
            var subOne = await appsDb.ApplicationSubscriptions.AsNoTracking()
                .SingleAsync(item => item.TenantId == tenantId.ToString() && item.ApplicationId == appOne.Id);
            Assert.Equal("ACTIVE", subOne.Status);
            Assert.Equal("APPROVED", subOne.ApprovalStatus);
            var entitlementCount = await appsDb.SubscriptionEntitlements.AsNoTracking()
                .CountAsync(item => item.SubscriptionId == subOne.Id && item.IsActive);
            Assert.True(entitlementCount > 0, "Expected active subscription entitlements after approval.");

            // Verify approval history recorded
            var history = await command.GetApprovalHistoryAsync(null, null, tenantId.ToString(), CancellationToken.None);
            Assert.Contains(history, item => item.EntityType == "TENANT" && item.Action == "APPROVED" && item.ActorUserId == adminId);
            Assert.Contains(history, item => item.EntityType == "APPLICATION_ACCESS_REQUEST" && item.Action == "APPROVED" && item.Comments == "Approved app 1");
            Assert.Contains(history, item => item.EntityType == "APPLICATION_ACCESS_REQUEST" && item.Action == "REJECTED" && item.Comments == "Not included in contract");

            // 5. Tenant Dashboard & Backend Launch Authorization
            var dashboardApps = await command.GetUserDashboardApplicationsAsync(owner.Id, CancellationToken.None);
            var dashAppOne = Assert.Single(dashboardApps, item => item.TenantId == tenantId.ToString() && item.ApplicationId == appOne.Id);
            var dashAppTwo = Assert.Single(dashboardApps, item => item.TenantId == tenantId.ToString() && item.ApplicationId == appTwo.Id);

            Assert.Equal("ACTIVE", dashAppOne.AccessStatus);
            Assert.True(dashAppOne.CanManageUsers);
            Assert.Equal("REJECTED", dashAppTwo.AccessStatus);
            Assert.Null(dashAppTwo.LaunchUrl);

            // Backend denies launch for rejected app and for non-member (tenant isolation)
            var rejectedLaunch = await command.AuthorizeLaunchAsync(owner.Id, tenantId, appTwo.Id, CancellationToken.None);
            Assert.False(rejectedLaunch.Allowed);

            var crossTenantLaunch = await command.AuthorizeLaunchAsync(invitedUser.Id, tenantId, appOne.Id, CancellationToken.None);
            Assert.False(crossTenantLaunch.Allowed);
            Assert.Equal("TENANT_ISOLATION_VIOLATION", crossTenantLaunch.ReasonCode);

            // 6. Tenant admin invites, approves, and allocates registered user enforcing tenant isolation & seat limit
            var nonAdminInvite = await command.InviteTenantMemberAsync(tenantId, new InviteTenantUserRequest(invitedUser.Email, null), invitedUser.Id, false, CancellationToken.None);
            Assert.Equal("FORBIDDEN", nonAdminInvite.ErrorCode);

            var invite = await command.InviteTenantMemberAsync(tenantId, new InviteTenantUserRequest(invitedUser.Email, null), owner.Id, false, CancellationToken.None);
            Assert.Null(invite.ErrorCode);
            Assert.Equal("PENDING", invite.Data!.Status);

            // Allocation blocked before member approval
            var allocBeforeApprove = await command.AllocateTenantUserAsync(
                tenantId,
                new AllocateTenantUserApplicationRequest(appOne.Id, invitedUser.Id, null, null),
                owner.Id,
                false,
                CancellationToken.None);
            Assert.Equal("TENANT_ISOLATION_VIOLATION", allocBeforeApprove.ErrorCode);

            var approvedMember = await command.ApproveTenantMemberAsync(tenantId, invitedUser.Id, new ApproveTenantUserRequest("TENANT_MEMBER"), owner.Id, false, CancellationToken.None);
            Assert.Null(approvedMember.ErrorCode);
            Assert.Equal("ACTIVE", approvedMember.Data!.Status);

            // Test seat-limit enforcement (set single-user limit = 1 on subOne -> rejects second user!)
            var trackedSub = await appsDb.ApplicationSubscriptions.SingleAsync(item => item.Id == subOne.Id);
            trackedSub.LicensedUserLimit = 1;
            await appsDb.SaveChangesAsync();

            var seatBlocked = await command.AllocateTenantUserAsync(
                tenantId,
                new AllocateTenantUserApplicationRequest(appOne.Id, invitedUser.Id, null, null),
                owner.Id,
                false,
                CancellationToken.None);
            Assert.Equal("LICENSED_SEAT_LIMIT_EXCEEDED", seatBlocked.ErrorCode);

            // Increase seat limit to 5 -> allocation succeeds
            trackedSub.LicensedUserLimit = 5;
            await appsDb.SaveChangesAsync();

            var allocated = await command.AllocateTenantUserAsync(
                tenantId,
                new AllocateTenantUserApplicationRequest(appOne.Id, invitedUser.Id, null, null),
                owner.Id,
                false,
                CancellationToken.None);
            Assert.Null(allocated.ErrorCode);
            Assert.Equal("ACTIVE", allocated.Data!.AllocationStatus);
        }
        finally
        {
            await appsTx.RollbackAsync();
            await authTx.RollbackAsync();
        }
    }
}
