using NexaService.Application.Features.Apps;

namespace NexaService.IntegrationTests;

public sealed class DashboardContextTests
{
    [Fact]
    public async Task Platform_admin_receives_platform_scope_and_can_switch_to_tenant_and_user_views()
    {
        var tenantId = Guid.NewGuid();
        var command = CreateCommand(
            snapshot: new DashboardAuthContextSnapshot(
                new DashboardUserIdentityDto("admin-1", "admin@nexa.test", "Platform Admin", "ACTIVE"),
                IsPlatformAdmin: true,
                HasExplicitBillingPermission: true,
                EffectiveRoles: new[] { "PLATFORM_SUPER_ADMIN" },
                EffectivePermissions: new[] { "ROLE_VIEW", "AUDIT_VIEW", "SETTINGS_MANAGE" },
                AdministeredAuthApplicationIds: Array.Empty<string>(),
                AdministeredAuthApplicationCodes: Array.Empty<string>(),
                Tenants: new[]
                {
                    new DashboardTenantMembershipDto(tenantId.ToString(), "NEXA", "Nexa Corp", "ACTIVE", true, true, true, true, new[] { "TENANT_OWNER" })
                },
                OnboardingTenants: new[]
                {
                    new OnboardingTenantDto(tenantId, null, "admin-1", null, null, "NEXA", "Nexa Corp", "ACTIVE", null, null, null, DateTime.UtcNow, DateTime.UtcNow)
                },
                AdminTenantIds: new HashSet<Guid> { tenantId }),
            isSubscriber: false,
            administeredAppIds: Array.Empty<string>(),
            dashboardApps: new[]
            {
                MakeApp("app-1", tenantId.ToString(), "ACTIVE", "https://app1.example.com", canManageUsers: true)
            });

        var result = await command.GetUserDashboardContextAsync("admin-1", new[] { "PLATFORM_SUPER_ADMIN" }, CancellationToken.None);

        Assert.NotNull(result);
        Assert.True(result.IsPlatformAdmin);
        Assert.Equal("PLATFORM_ADMIN", result.DefaultScope);
        Assert.Contains("PLATFORM_ADMIN", result.AvailableScopes);
        Assert.Contains("TENANT_OWNER", result.AvailableScopes);
        Assert.Contains("APPLICATION_USER", result.AvailableScopes);
        Assert.Single(result.Applications);
        Assert.True(result.Applications.First().CanAdministerApplication);
        Assert.Equal("https://app1.example.com", result.Applications.First().LaunchUrl);
    }

    [Fact]
    public async Task Subscriber_status_never_grants_application_admin_and_billing_requires_explicit_permission()
    {
        var tenantId = Guid.NewGuid();
        var command = CreateCommand(
            snapshot: new DashboardAuthContextSnapshot(
                new DashboardUserIdentityDto("sub-1", "owner@acme.test", "Acme Owner", "ACTIVE"),
                IsPlatformAdmin: false,
                HasExplicitBillingPermission: false,
                EffectiveRoles: new[] { "TENANT_OWNER", "SUBSCRIBER" },
                EffectivePermissions: new[] { "TENANT_MANAGE_USERS" },
                AdministeredAuthApplicationIds: Array.Empty<string>(),
                AdministeredAuthApplicationCodes: Array.Empty<string>(),
                Tenants: new[]
                {
                    new DashboardTenantMembershipDto(tenantId.ToString(), "ACME", "Acme Inc", "ACTIVE", true, true, true, false, new[] { "TENANT_OWNER" })
                },
                OnboardingTenants: new[]
                {
                    new OnboardingTenantDto(tenantId, "sub-rec-1", "sub-1", null, null, "ACME", "Acme Inc", "ACTIVE", null, null, null, DateTime.UtcNow, DateTime.UtcNow)
                },
                AdminTenantIds: new HashSet<Guid> { tenantId }),
            isSubscriber: true,
            administeredAppIds: Array.Empty<string>(),
            dashboardApps: new[]
            {
                MakeApp("app-1", tenantId.ToString(), "EXPIRED", "https://app1.example.com", canManageUsers: true)
            });

        var result = await command.GetUserDashboardContextAsync("sub-1", new[] { "USER" }, CancellationToken.None);

        Assert.NotNull(result);
        Assert.True(result.IsSubscriber);
        Assert.False(result.IsPlatformAdmin);
        Assert.False(result.IsApplicationAdmin);
        Assert.False(result.CanManageBilling);
        Assert.Equal("TENANT_OWNER", result.DefaultScope);
        Assert.DoesNotContain("APPLICATION_ADMIN", result.AvailableScopes);

        var app = Assert.Single(result.Applications);
        Assert.Null(app.LaunchUrl); // Expired subscription NEVER exposes launchUrl
        Assert.False(app.CanAdministerApplication); // Subscriber status never grants app admin
        Assert.False(app.CanRenewSubscription); // No explicit billing permission
    }

    [Fact]
    public async Task Subscriber_with_explicit_billing_permission_can_renew_expired_subscription_but_not_launch()
    {
        var tenant1 = Guid.NewGuid();
        var tenant2 = Guid.NewGuid();
        var command = CreateCommand(
            snapshot: new DashboardAuthContextSnapshot(
                new DashboardUserIdentityDto("sub-billing", "billing@acme.test", "Billing Owner", "ACTIVE"),
                IsPlatformAdmin: false,
                HasExplicitBillingPermission: true,
                EffectiveRoles: new[] { "TENANT_OWNER", "BILLING_ADMIN" },
                EffectivePermissions: new[] { "SUBSCRIPTION_MANAGE" },
                AdministeredAuthApplicationIds: Array.Empty<string>(),
                AdministeredAuthApplicationCodes: Array.Empty<string>(),
                Tenants: new[]
                {
                    new DashboardTenantMembershipDto(tenant1.ToString(), "ACME1", "Acme North", "ACTIVE", true, true, true, true, new[] { "TENANT_OWNER" }),
                    new DashboardTenantMembershipDto(tenant2.ToString(), "ACME2", "Acme South", "ACTIVE", true, true, true, true, new[] { "TENANT_OWNER" })
                },
                OnboardingTenants: new[]
                {
                    new OnboardingTenantDto(tenant1, "sub-1", "sub-billing", null, null, "ACME1", "Acme North", "ACTIVE", null, null, null, DateTime.UtcNow, DateTime.UtcNow),
                    new OnboardingTenantDto(tenant2, "sub-1", "sub-billing", null, null, "ACME2", "Acme South", "ACTIVE", null, null, null, DateTime.UtcNow, DateTime.UtcNow)
                },
                AdminTenantIds: new HashSet<Guid> { tenant1, tenant2 }),
            isSubscriber: true,
            administeredAppIds: Array.Empty<string>(),
            dashboardApps: new[]
            {
                MakeApp("app-1", tenant1.ToString(), "EXPIRED", "https://app1.example.com", canManageUsers: true),
                MakeApp("app-2", tenant2.ToString(), "ACTIVE", "https://app2.example.com", canManageUsers: true)
            });

        var result = await command.GetUserDashboardContextAsync("sub-billing", new[] { "USER" }, CancellationToken.None);

        Assert.NotNull(result);
        Assert.True(result.CanManageBilling);
        Assert.Equal(2, result.Tenants.Count);

        var expiredApp = result.Applications.Single(a => a.ApplicationId == "app-1");
        Assert.Null(expiredApp.LaunchUrl);
        Assert.True(expiredApp.CanRenewSubscription);
        Assert.False(expiredApp.CanAdministerApplication);

        var activeApp = result.Applications.Single(a => a.ApplicationId == "app-2");
        Assert.Equal("https://app2.example.com", activeApp.LaunchUrl);
        Assert.False(activeApp.CanRenewSubscription);
    }

    [Fact]
    public async Task Tenant_application_admin_can_administer_only_assigned_applications()
    {
        var tenantId = Guid.NewGuid();
        var command = CreateCommand(
            snapshot: new DashboardAuthContextSnapshot(
                new DashboardUserIdentityDto("app-admin", "appadmin@acme.test", "App Admin", "ACTIVE"),
                IsPlatformAdmin: false,
                HasExplicitBillingPermission: false,
                EffectiveRoles: new[] { "APPLICATION_ADMIN" },
                EffectivePermissions: Array.Empty<string>(),
                AdministeredAuthApplicationIds: new[] { "app-1" },
                AdministeredAuthApplicationCodes: new[] { "APP-1" },
                Tenants: new[]
                {
                    new DashboardTenantMembershipDto(tenantId.ToString(), "ACME", "Acme Inc", "ACTIVE", false, false, false, false, Array.Empty<string>())
                },
                OnboardingTenants: new[]
                {
                    new OnboardingTenantDto(tenantId, null, null, null, null, "ACME", "Acme Inc", "ACTIVE", null, null, null, DateTime.UtcNow, DateTime.UtcNow)
                },
                AdminTenantIds: new HashSet<Guid>()),
            isSubscriber: false,
            administeredAppIds: new[] { "app-1" },
            dashboardApps: new[]
            {
                MakeApp("app-1", tenantId.ToString(), "ACTIVE", "https://app1.example.com", canManageUsers: false),
                MakeApp("app-2", tenantId.ToString(), "ACTIVE", "https://app2.example.com", canManageUsers: false)
            });

        var result = await command.GetUserDashboardContextAsync("app-admin", new[] { "APPLICATION_ADMIN" }, CancellationToken.None);

        Assert.NotNull(result);
        Assert.True(result.IsApplicationAdmin);
        Assert.Equal("APPLICATION_ADMIN", result.DefaultScope);
        Assert.True(result.Applications.Single(a => a.ApplicationId == "app-1").CanAdministerApplication);
        Assert.False(result.Applications.Single(a => a.ApplicationId == "app-2").CanAdministerApplication);
    }

    [Fact]
    public async Task Application_user_viewer_gets_only_user_scope_and_assigned_apps()
    {
        var tenantId = Guid.NewGuid();
        var command = CreateCommand(
            snapshot: new DashboardAuthContextSnapshot(
                new DashboardUserIdentityDto("viewer-1", "viewer@acme.test", "Viewer User", "ACTIVE"),
                IsPlatformAdmin: false,
                HasExplicitBillingPermission: false,
                EffectiveRoles: new[] { "USER" },
                EffectivePermissions: Array.Empty<string>(),
                AdministeredAuthApplicationIds: Array.Empty<string>(),
                AdministeredAuthApplicationCodes: Array.Empty<string>(),
                Tenants: new[]
                {
                    new DashboardTenantMembershipDto(tenantId.ToString(), "ACME", "Acme Inc", "ACTIVE", false, false, false, false, Array.Empty<string>())
                },
                OnboardingTenants: new[]
                {
                    new OnboardingTenantDto(tenantId, null, null, null, null, "ACME", "Acme Inc", "ACTIVE", null, null, null, DateTime.UtcNow, DateTime.UtcNow)
                },
                AdminTenantIds: new HashSet<Guid>()),
            isSubscriber: false,
            administeredAppIds: Array.Empty<string>(),
            dashboardApps: new[]
            {
                MakeApp("app-1", tenantId.ToString(), "ACTIVE", "https://app1.example.com", canManageUsers: false),
                MakeApp("app-2", tenantId.ToString(), "PENDING", null, canManageUsers: false)
            });

        var result = await command.GetUserDashboardContextAsync("viewer-1", new[] { "USER" }, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("APPLICATION_USER", result.DefaultScope);
        Assert.Equal(new[] { "APPLICATION_USER" }, result.AvailableScopes);
        Assert.False(result.CanManageBilling);
        Assert.All(result.Applications, app =>
        {
            Assert.False(app.CanAdministerApplication);
            Assert.False(app.CanRenewSubscription);
            Assert.False(app.CanManageUsers);
        });
    }

    private static DashboardApplicationDto MakeApp(string appId, string tenantId, string status, string? launchUrl, bool canManageUsers) =>
        new(
            appId,
            appId.ToUpperInvariant(),
            $"App {appId}",
            null,
            tenantId,
            $"Tenant {tenantId}",
            "pkg-1",
            "PKG_1",
            "Standard",
            status,
            status,
            DateTime.UtcNow.AddDays(status == "EXPIRED" ? -10 : 30),
            false,
            launchUrl,
            canManageUsers,
            "APPLICATION_USER",
            null);

    private static DashboardContextCommand CreateCommand(
        DashboardAuthContextSnapshot snapshot,
        bool isSubscriber,
        IReadOnlyCollection<string> administeredAppIds,
        IReadOnlyCollection<DashboardApplicationDto> dashboardApps)
    {
        return new DashboardContextCommand(
            new FakeAuthContextRepo(snapshot),
            new FakeAppsContextRepo(isSubscriber, administeredAppIds),
            new FakeOnboardingDashboardRepo(dashboardApps));
    }

    private sealed class FakeAuthContextRepo(DashboardAuthContextSnapshot snapshot) : IDashboardContextAuthRepository
    {
        public Task<DashboardAuthContextSnapshot> GetAuthContextAsync(string userId, IReadOnlyCollection<string> jwtRoles, CancellationToken cancellationToken)
            => Task.FromResult(snapshot);
    }

    private sealed class FakeAppsContextRepo(bool isSubscriber, IReadOnlyCollection<string> administeredAppIds) : IDashboardContextAppsRepository
    {
        public Task<bool> HasSubscriberRecordAsync(string userId, CancellationToken cancellationToken)
            => Task.FromResult(isSubscriber);

        public Task<IReadOnlyCollection<string>> ResolveAdministeredApplicationIdsAsync(
            string userId,
            IReadOnlyCollection<string> authApplicationIds,
            IReadOnlyCollection<string> authApplicationCodes,
            IReadOnlyCollection<string> activeTenantIds,
            CancellationToken cancellationToken)
            => Task.FromResult(administeredAppIds);
    }

    private sealed class FakeOnboardingDashboardRepo(IReadOnlyCollection<DashboardApplicationDto> apps) : ISubscriberOnboardingRepository
    {
        public Task<IReadOnlyCollection<DashboardApplicationDto>> ListDashboardApplicationsAsync(string userId, IReadOnlyCollection<OnboardingTenantDto> userTenants, IReadOnlySet<Guid> adminTenantIds, CancellationToken cancellationToken)
            => Task.FromResult(apps);

        public Task<IReadOnlyCollection<EligibleApplicationDto>> ListEligibleApplicationsAsync(CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<SubscriberDto>> ListSubscribersAsync(string? ownerUserId, string? status, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<SubscriberDto?> GetSubscriberByIdAsync(string subscriberId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<SubscriberDto>> CreateSubscriberAsync(string ownerUserId, string subscriberType, string displayName, string? organizationName, string contactEmail, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<SubscriberDto>> DecideSubscriberAsync(string subscriberId, bool approve, string actorId, string? comments, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task RecordApprovalHistoryAsync(string entityType, string entityId, string? tenantId, string? applicationId, string action, string? previousStatus, string newStatus, string actorUserId, string? comments, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<ApprovalHistoryDto>> ListApprovalHistoryAsync(string? entityType, string? entityId, string? tenantId, int limit, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<IReadOnlyCollection<PendingApplicationAccessRequestDto>>> SubmitApplicationRequestsAsync(string tenantId, string subscriberOwnerUserId, IReadOnlyCollection<ApplicationSelectionRequest> applications, string actorId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<PendingApplicationAccessRequestDto>> ListApplicationRequestsAsync(string? status, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<PendingApplicationAccessRequestDto>> ApproveApplicationRequestAsync(string requestId, string? tenantOwnerUserId, bool isTenantActive, string actorId, string? comments, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<PendingApplicationAccessRequestDto>> RejectApplicationRequestAsync(string requestId, string actorId, string? comments, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<ApplicationAllocationDto>> AllocateTenantUserToApplicationAsync(string tenantId, string applicationId, string targetUserId, string? roleCode, DateTime? allocationEnd, string actorId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<IReadOnlyDictionary<string, IReadOnlyCollection<string>>> ListTenantAllocatedApplicationsByUserAsync(string tenantId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<LaunchAuthorizationResult> AuthorizeLaunchAsync(string userId, OnboardingTenantDto tenant, string applicationId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<PackageRevalidationResultDto> RevalidatePackageAsync(RevalidateSubscriptionPackageRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
    }
}
