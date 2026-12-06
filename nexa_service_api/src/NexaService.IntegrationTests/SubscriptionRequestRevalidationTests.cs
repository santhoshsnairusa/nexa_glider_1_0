using NexaService.Application.Features.Apps;
using NexaService.Application.Features.Auth.Commands;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.IntegrationTests;

public sealed class SubscriptionRequestRevalidationTests
{
    [Fact]
    public async Task Revalidate_rejects_missing_application_or_package_id()
    {
        var command = CreateOnboardingCommand(new RevalidationStubRepo());

        var result = await command.RevalidateSubscriptionPackageAsync(
            new RevalidateSubscriptionPackageRequest("", "pkg-1", "MONTHLY", 5, 49m, "USD"),
            CancellationToken.None);

        Assert.False(result.Eligible);
        Assert.Equal("VALIDATION_ERROR", result.ReasonCode);
    }

    [Fact]
    public async Task Revalidate_returns_price_changed_when_server_price_differs()
    {
        var repo = new RevalidationStubRepo
        {
            RevalidationResponse = new PackageRevalidationResultDto(
                Eligible: true,
                PriceChanged: true,
                ApplicationName: "Nexa CRM",
                PackageCode: "PRO",
                PackageName: "Pro Plan",
                PricingModel: "PER_USER",
                BillingCycle: "YEARLY",
                CurrentPrice: 280m,
                CurrentMonthlyPrice: 25m,
                CurrentAnnualPrice: 280m,
                Currency: "USD",
                MinimumSeats: 5,
                MaximumUsers: 100,
                TrialDays: 14,
                ReasonCode: "PRICE_CHANGED",
                Message: "Package price updated to USD 280.00.")
        };
        var command = CreateOnboardingCommand(repo);

        var result = await command.RevalidateSubscriptionPackageAsync(
            new RevalidateSubscriptionPackageRequest("app-1", "pkg-1", "YEARLY", 5, 240m, "USD"),
            CancellationToken.None);

        Assert.True(result.Eligible);
        Assert.True(result.PriceChanged);
        Assert.Equal(280m, result.CurrentPrice);
        Assert.Equal("PRICE_CHANGED", result.ReasonCode);
    }

    [Fact]
    public async Task Submit_application_request_rejects_non_admin_tenant_member_and_preserves_tenant_boundary()
    {
        var tenantId = Guid.NewGuid();
        var authRepo = new RevalidationAuthTenantStub(isTenantAdmin: false);
        var command = CreateOnboardingCommand(new RevalidationStubRepo(), authRepo);

        var result = await command.SubmitTenantApplicationRequestsAsync(
            tenantId,
            new SubmitTenantApplicationRequestsRequest(
                new[] { new ApplicationSelectionRequest("app-1", "pkg-1", null, null, "YEARLY", 5, null, "User", "user@acme.test", 240m, "USD") }),
            "viewer-user",
            CancellationToken.None);

        Assert.Equal("FORBIDDEN", result.ErrorCode);
    }

    [Fact]
    public async Task Submit_application_request_propagates_server_price_changed_conflict()
    {
        var tenantId = Guid.NewGuid();
        var repo = new RevalidationStubRepo
        {
            SubmitResult = new OnboardingOperationResult<IReadOnlyCollection<PendingApplicationAccessRequestDto>>(
                null,
                "PRICE_CHANGED",
                "Package pricing changed to USD 280.00. Please review and confirm the updated price.")
        };
        var authRepo = new RevalidationAuthTenantStub(isTenantAdmin: true);
        var command = CreateOnboardingCommand(repo, authRepo);

        var result = await command.SubmitTenantApplicationRequestsAsync(
            tenantId,
            new SubmitTenantApplicationRequestsRequest(
                new[] { new ApplicationSelectionRequest("app-1", "pkg-1", null, null, "YEARLY", 5, null, "Owner", "owner@acme.test", 240m, "USD") }),
            "owner-user",
            CancellationToken.None);

        Assert.Equal("PRICE_CHANGED", result.ErrorCode);
        Assert.Contains("280.00", result.ErrorMessage);
    }

    [Fact]
    public async Task Subscription_command_enriches_subscriptions_and_allocations_with_tenant_and_user_names()
    {
        var tenantId = Guid.NewGuid();
        var subRepo = new SubscriptionEnrichmentStubRepo(tenantId);
        var authRepo = new EnrichmentAuthTenantStub(tenantId);
        var command = new ApplicationSubscriptionCommand(subRepo, authRepo);

        var subs = await command.ListAsync("app-1", null, CancellationToken.None);
        var sub = Assert.Single(subs);
        Assert.Equal("Acme Marine Corp", sub.TenantName);
        Assert.Equal("ACME", sub.TenantCode);
        Assert.Equal("Enterprise Pro", sub.PackageName);

        var allocs = await command.ListAllocationsAsync("app-1", CancellationToken.None);
        var alloc = Assert.Single(allocs);
        Assert.Equal("Acme Marine Corp", alloc.TenantName);
        Assert.Equal("Alex Morgan", alloc.UserDisplayName);
        Assert.Equal("Enterprise Pro", alloc.PackageName);
    }

    private sealed class SubscriptionEnrichmentStubRepo(Guid tenantId) : IApplicationSubscriptionRepository
    {
        public Task<IReadOnlyCollection<ApplicationSubscriptionDto>> ListAsync(string? applicationId, string? tenantIdFilter, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<ApplicationSubscriptionDto>>(new[]
            {
                new ApplicationSubscriptionDto(
                    "sub-1", "app-1", tenantId.ToString(), "pkg-1",
                    DateTime.UtcNow, null, 25, "ACTIVE", null, "MONTHLY", 99m, "USD",
                    null, 5, null, null, "PAID", "APPROVED", DateTime.UtcNow, DateTime.UtcNow,
                    PackageCode: "PKG_PRO", PackageName: "Enterprise Pro", PackageTier: "ENTERPRISE", ActiveAllocationCount: 1)
            });

        public Task<SubscriptionOperationResult> CreateAsync(CreateApplicationSubscriptionRequest request, string actorId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        public Task<IReadOnlyCollection<ApplicationAllocationDto>> ListAllocationsAsync(string applicationId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<ApplicationAllocationDto>>(new[]
            {
                new ApplicationAllocationDto(
                    "alloc-1", "app-1", "sub-1", tenantId.ToString(), "user-1", "STANDARD_USER",
                    DateTime.UtcNow, null, "APPROVED", "ACTIVE", null, null, null, null, null, null, null,
                    DateTime.UtcNow, DateTime.UtcNow, PackageId: "pkg-1", PackageName: "Enterprise Pro")
            });

        public Task<AllocationOperationResult> CreateAllocationAsync(CreateApplicationAllocationRequest request, string actorId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        public Task<AllocationOperationResult> RevokeAllocationAsync(string allocationId, string actorId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
    }

    private sealed class EnrichmentAuthTenantStub(Guid tenantId) : IAuthTenantRepository
    {
        public Task<AuthIdentitySummary?> GetUserByIdAsync(string userId, CancellationToken cancellationToken) => Task.FromResult<AuthIdentitySummary?>(null);
        public Task<AuthIdentitySummary?> FindUserByEmailOrIdAsync(string emailOrUserId, CancellationToken cancellationToken) => Task.FromResult<AuthIdentitySummary?>(null);
        public Task<IReadOnlyDictionary<string, AuthIdentitySummary>> GetUsersByIdsAsync(IEnumerable<string> userIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, AuthIdentitySummary>>(new Dictionary<string, AuthIdentitySummary>
            {
                ["user-1"] = new AuthIdentitySummary("user-1", "alex@acme.test", "Alex Morgan", "ACTIVE")
            });
        public Task<IReadOnlyCollection<OnboardingTenantDto>> ListTenantsAsync(string? ownerUserId, string? subscriberId, string? status, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<OnboardingTenantDto>>(new[]
            {
                new OnboardingTenantDto(tenantId, null, "owner-1", null, null, "ACME", "Acme Marine Corp", "ACTIVE", null, null, null, DateTime.UtcNow, DateTime.UtcNow)
            });
        public Task<IReadOnlyCollection<OnboardingTenantDto>> ListTenantsForUserAsync(string userId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<OnboardingTenantDto>>(Array.Empty<OnboardingTenantDto>());
        public Task<OnboardingTenantDto?> GetTenantByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<OnboardingTenantDto?>(null);
        public Task<OnboardingOperationResult<OnboardingTenantDto>> CreateTenantAsync(CreateAuthTenantRecord request, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<OnboardingTenantDto>> UpdateTenantApprovalStatusAsync(Guid id, string targetStatus, string actorId, string? reviewNotes, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<bool> IsTenantAdminAsync(Guid id, string userId, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<IReadOnlyCollection<Guid>> GetActiveAdminTenantIdsAsync(string userId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<Guid>>(Array.Empty<Guid>());
        public Task<bool> IsActiveTenantMemberAsync(Guid id, string userId, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<IReadOnlyCollection<TenantMemberDto>> ListTenantMembersAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<TenantMemberDto>>(Array.Empty<TenantMemberDto>());
        public Task<OnboardingOperationResult<TenantMemberDto>> InviteMemberAsync(Guid id, string targetUserId, string? roleCode, string actorId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<TenantMemberDto>> ApproveMemberAsync(Guid id, string targetUserId, string? roleCode, string actorId, CancellationToken cancellationToken) => throw new NotImplementedException();
    }

    private static SubscriberTenantOnboardingCommand CreateOnboardingCommand(
        ISubscriberOnboardingRepository onboardingRepo,
        IAuthTenantRepository? authRepo = null) =>
        new(
            onboardingRepo,
            authRepo ?? new RevalidationAuthTenantStub(isTenantAdmin: true),
            new LookupQuery(new StubLookupRepository()));

    private sealed class StubLookupRepository : ILookupRepository
    {
        public Task<LookupCategoryDto?> GetActiveCategoryAsync(string code, CancellationToken cancellationToken) =>
            Task.FromResult<LookupCategoryDto?>(null);
        public Task<LookupCategoryDto?> GetManagedCategoryAsync(string code, CancellationToken cancellationToken) =>
            Task.FromResult<LookupCategoryDto?>(null);
        public Task<LookupWriteResult> CreateValueAsync(string categoryCode, CreateLookupValueRequest request, string actorId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
        public Task<LookupWriteResult> UpdateValueAsync(string categoryCode, Guid id, UpdateLookupValueRequest request, string actorId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
    }

    private sealed class RevalidationAuthTenantStub : IAuthTenantRepository
    {
        private readonly bool isTenantAdmin;

        public RevalidationAuthTenantStub(bool isTenantAdmin) => this.isTenantAdmin = isTenantAdmin;

        public Task<AuthIdentitySummary?> GetUserByIdAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult<AuthIdentitySummary?>(new AuthIdentitySummary(userId, "owner@acme.test", "Acme Owner", "ACTIVE"));

        public Task<AuthIdentitySummary?> FindUserByEmailOrIdAsync(string emailOrUserId, CancellationToken cancellationToken) =>
            Task.FromResult<AuthIdentitySummary?>(null);

        public Task<IReadOnlyDictionary<string, AuthIdentitySummary>> GetUsersByIdsAsync(IEnumerable<string> userIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, AuthIdentitySummary>>(new Dictionary<string, AuthIdentitySummary>());

        public Task<IReadOnlyCollection<OnboardingTenantDto>> ListTenantsAsync(string? ownerUserId, string? subscriberId, string? status, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<OnboardingTenantDto>>(Array.Empty<OnboardingTenantDto>());

        public Task<IReadOnlyCollection<OnboardingTenantDto>> ListTenantsForUserAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<OnboardingTenantDto>>(Array.Empty<OnboardingTenantDto>());

        public Task<OnboardingTenantDto?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken) =>
            Task.FromResult<OnboardingTenantDto?>(new OnboardingTenantDto(tenantId, "sub-1", "owner-user", "Acme Owner", "owner@acme.test", "ACME", "Acme Inc", "ACTIVE", null, null, null, DateTime.UtcNow, DateTime.UtcNow));

        public Task<OnboardingOperationResult<OnboardingTenantDto>> CreateTenantAsync(CreateAuthTenantRecord request, CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        public Task<OnboardingOperationResult<OnboardingTenantDto>> UpdateTenantApprovalStatusAsync(Guid tenantId, string targetStatus, string actorId, string? reviewNotes, CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        public Task<bool> IsTenantAdminAsync(Guid tenantId, string userId, CancellationToken cancellationToken) =>
            Task.FromResult(isTenantAdmin);

        public Task<IReadOnlyCollection<Guid>> GetActiveAdminTenantIdsAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<Guid>>(Array.Empty<Guid>());

        public Task<bool> IsActiveTenantMemberAsync(Guid tenantId, string userId, CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task<IReadOnlyCollection<TenantMemberDto>> ListTenantMembersAsync(Guid tenantId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<TenantMemberDto>>(Array.Empty<TenantMemberDto>());

        public Task<OnboardingOperationResult<TenantMemberDto>> InviteMemberAsync(Guid tenantId, string targetUserId, string? roleCode, string actorId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        public Task<OnboardingOperationResult<TenantMemberDto>> ApproveMemberAsync(Guid tenantId, string targetUserId, string? roleCode, string actorId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
    }

    private sealed class RevalidationStubRepo : ISubscriberOnboardingRepository
    {
        public PackageRevalidationResultDto? RevalidationResponse { get; set; }
        public OnboardingOperationResult<IReadOnlyCollection<PendingApplicationAccessRequestDto>>? SubmitResult { get; set; }

        public Task<PackageRevalidationResultDto> RevalidatePackageAsync(RevalidateSubscriptionPackageRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(RevalidationResponse ?? new PackageRevalidationResultDto(
                true, false, "App", "PRO", "Pro", "PER_USER", request.BillingCycle ?? "MONTHLY",
                49m, 49m, 490m, "USD", 1, 50, 0, null, null));

        public Task<OnboardingOperationResult<IReadOnlyCollection<PendingApplicationAccessRequestDto>>> SubmitApplicationRequestsAsync(
            string tenantId, string subscriberOwnerUserId, IReadOnlyCollection<ApplicationSelectionRequest> applications, string actorId, CancellationToken cancellationToken) =>
            Task.FromResult(SubmitResult ?? new OnboardingOperationResult<IReadOnlyCollection<PendingApplicationAccessRequestDto>>(
                Array.Empty<PendingApplicationAccessRequestDto>(), null));

        public Task<IReadOnlyCollection<EligibleApplicationDto>> ListEligibleApplicationsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<EligibleApplicationDto>>(Array.Empty<EligibleApplicationDto>());
        public Task<IReadOnlyCollection<SubscriberDto>> ListSubscribersAsync(string? ownerUserId, string? status, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<SubscriberDto>>(Array.Empty<SubscriberDto>());
        public Task<SubscriberDto?> GetSubscriberByIdAsync(string subscriberId, CancellationToken cancellationToken) =>
            Task.FromResult<SubscriberDto?>(null);
        public Task<OnboardingOperationResult<SubscriberDto>> CreateSubscriberAsync(string ownerUserId, string subscriberType, string displayName, string? organizationName, string contactEmail, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
        public Task<OnboardingOperationResult<SubscriberDto>> DecideSubscriberAsync(string subscriberId, bool approve, string actorId, string? comments, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
        public Task RecordApprovalHistoryAsync(string entityType, string entityId, string? tenantId, string? applicationId, string action, string? previousStatus, string newStatus, string actorUserId, string? comments, CancellationToken cancellationToken) =>
            Task.CompletedTask;
        public Task<IReadOnlyCollection<ApprovalHistoryDto>> ListApprovalHistoryAsync(string? entityType, string? entityId, string? tenantId, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<ApprovalHistoryDto>>(Array.Empty<ApprovalHistoryDto>());
        public Task<IReadOnlyCollection<PendingApplicationAccessRequestDto>> ListApplicationRequestsAsync(string? status, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<PendingApplicationAccessRequestDto>>(Array.Empty<PendingApplicationAccessRequestDto>());
        public Task<OnboardingOperationResult<PendingApplicationAccessRequestDto>> ApproveApplicationRequestAsync(string requestId, string? tenantOwnerUserId, bool isTenantActive, string actorId, string? comments, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
        public Task<OnboardingOperationResult<PendingApplicationAccessRequestDto>> RejectApplicationRequestAsync(string requestId, string actorId, string? comments, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
        public Task<OnboardingOperationResult<ApplicationAllocationDto>> AllocateTenantUserToApplicationAsync(string tenantId, string applicationId, string targetUserId, string? roleCode, DateTime? allocationEnd, string actorId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
        public Task<IReadOnlyDictionary<string, IReadOnlyCollection<string>>> ListTenantAllocatedApplicationsByUserAsync(string tenantId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, IReadOnlyCollection<string>>>(new Dictionary<string, IReadOnlyCollection<string>>());
        public Task<IReadOnlyCollection<DashboardApplicationDto>> ListDashboardApplicationsAsync(string userId, IReadOnlyCollection<OnboardingTenantDto> userTenants, IReadOnlySet<Guid> adminTenantIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<DashboardApplicationDto>>(Array.Empty<DashboardApplicationDto>());
        public Task<LaunchAuthorizationResult> AuthorizeLaunchAsync(string userId, OnboardingTenantDto tenant, string applicationId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
    }
}
