using NexaService.Application.Features.Apps;
using NexaService.Application.Features.Auth.Commands;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.IntegrationTests;

public sealed class SalesRequestTests
{
    [Fact]
    public async Task Anonymous_business_and_individual_requests_validate_required_fields_and_prevent_duplicates()
    {
        var repo = new InMemorySalesRequestRepo { SuggestedSubscriberId = "sub-suggested-99" };
        var cmd = CreateCommand(repo, new StubOnboardingRepo(), new StubAuthTenantRepo());

        // Business missing business name -> rejected
        var badBiz = await cmd.SubmitPublicRequestAsync(
            new SubmitPublicSalesRequestInput("app-1", "pkg-1", "MONTHLY", 5, 49m, "USD", "NEW_CUSTOMER", "BUSINESS", "", "Jane", "jane@acme.test", null, null, null, "PUBLIC_CATALOG", null, null),
            authenticatedUserId: null,
            CancellationToken.None);
        Assert.Equal("BUSINESS_NAME_REQUIRED", badBiz.ErrorCode);

        // Individual missing full name -> rejected
        var badInd = await cmd.SubmitPublicRequestAsync(
            new SubmitPublicSalesRequestInput("app-1", "pkg-1", "MONTHLY", 1, 49m, "USD", "NEW_CUSTOMER", "INDIVIDUAL", null, "", "solo@example.test", null, null, null, "PUBLIC_CATALOG", null, null),
            authenticatedUserId: null,
            CancellationToken.None);
        Assert.Equal("CONTACT_NAME_REQUIRED", badInd.ErrorCode);

        // Valid anonymous business request succeeds with server-generated SRQ number & internal suggestion only
        var created = await cmd.SubmitPublicRequestAsync(
            new SubmitPublicSalesRequestInput("app-1", "pkg-1", "YEARLY", 5, 490m, "USD", "NEW_CUSTOMER", "BUSINESS", "Acme Marine", "Jane Doe", "jane@acme.test", "+15550100", "Procurement", "Need Q2 rollout", "EMBEDDED_IFRAME", "spoofed-tenant", "idem-1"),
            authenticatedUserId: null,
            CancellationToken.None);
        Assert.Null(created.ErrorCode);
        Assert.NotNull(created.Data);
        Assert.StartsWith("SRQ-", created.Data!.RequestNumber);

        var stored = Assert.Single(repo.Items);
        Assert.Equal("PROSPECT", stored.CustomerRelationship);
        Assert.Null(stored.VerifiedUserId);
        Assert.Null(stored.VerifiedSubscriberId);
        Assert.Null(stored.VerifiedTenantId); // Public client cannot set customer/tenant links
        Assert.Equal("sub-suggested-99", stored.SuggestedSubscriberId); // Internal review suggestion only

        // Exact idempotency key replays cleanly without creating a second row
        var replay = await cmd.SubmitPublicRequestAsync(
            new SubmitPublicSalesRequestInput("app-1", "pkg-1", "YEARLY", 5, 490m, "USD", "NEW_CUSTOMER", "BUSINESS", "Acme Marine", "Jane Doe", "jane@acme.test", null, null, null, "EMBEDDED_IFRAME", null, "idem-1"),
            authenticatedUserId: null,
            CancellationToken.None);
        Assert.Null(replay.ErrorCode);
        Assert.Equal(created.Data.RequestNumber, replay.Data!.RequestNumber);
        Assert.Single(repo.Items);

        // Different submission for same open (email, app, pkg, cycle) -> DUPLICATE_SALES_REQUEST
        var dup = await cmd.SubmitPublicRequestAsync(
            new SubmitPublicSalesRequestInput("app-1", "pkg-1", "YEARLY", 5, 490m, "USD", "NEW_CUSTOMER", "BUSINESS", "Acme Marine", "Jane Doe", "jane@acme.test", null, null, null, "EMBEDDED_IFRAME", null, "idem-2"),
            authenticatedUserId: null,
            CancellationToken.None);
        Assert.Equal("DUPLICATE_SALES_REQUEST", dup.ErrorCode);
    }

    [Fact]
    public async Task Auth_identity_alone_is_not_existing_customer_and_tenant_isolation_is_enforced()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var repo = new InMemorySalesRequestRepo();

        // Case 1: Authenticated user with NO subscriber and NO tenant -> IsExistingCustomer = false -> PROSPECT
        var noCustomerCmd = CreateCommand(
            repo,
            new StubOnboardingRepo { Subscribers = Array.Empty<SubscriberDto>() },
            new StubAuthTenantRepo { UserTenants = Array.Empty<OnboardingTenantDto>() });

        var prospectCtx = await noCustomerCmd.GetVerifiedCustomerContextAsync("user-no-org", CancellationToken.None);
        Assert.NotNull(prospectCtx);
        Assert.False(prospectCtx!.IsExistingCustomer);

        var prospectRes = await noCustomerCmd.SubmitPublicRequestAsync(
            new SubmitPublicSalesRequestInput("app-1", "pkg-1", "MONTHLY", 2, 49m, "USD", "EXISTING_CUSTOMER", "INDIVIDUAL", null, "New User", "new@acme.test", null, null, null, "PUBLIC_CATALOG", null, "idem-p1"),
            authenticatedUserId: "user-no-org",
            CancellationToken.None);
        Assert.Null(prospectRes.ErrorCode);
        Assert.Equal("PROSPECT", repo.Items.Last().CustomerRelationship);
        Assert.Equal("user-no-org", repo.Items.Last().VerifiedUserId);

        // Case 2: Verified existing customer with authorized tenant -> rejects unauthorized tenant (isolation), accepts authorized tenant
        var customerCmd = CreateCommand(
            repo,
            new StubOnboardingRepo
            {
                Subscribers = new[] { new SubscriberDto("sub-1", "user-cust", null, null, "ORGANIZATION", "Acme", "Acme Corp", "cust@acme.test", "ACTIVE", null, null, null, DateTime.UtcNow, DateTime.UtcNow) }
            },
            new StubAuthTenantRepo
            {
                UserTenants = new[] { new OnboardingTenantDto(tenantId, "sub-1", "user-cust", null, null, "ACME", "Acme Corp", "ACTIVE", null, null, null, DateTime.UtcNow, DateTime.UtcNow) }
            });

        var forbiddenTenant = await customerCmd.SubmitPublicRequestAsync(
            new SubmitPublicSalesRequestInput("app-1", "pkg-1", "MONTHLY", 2, 49m, "USD", "EXISTING_CUSTOMER", "BUSINESS", "Acme Corp", "Owner", "cust@acme.test", null, null, null, "PUBLIC_CATALOG", otherTenantId.ToString(), "idem-c1"),
            authenticatedUserId: "user-cust",
            CancellationToken.None);
        Assert.Equal("TENANT_ISOLATION_VIOLATION", forbiddenTenant.ErrorCode);

        var okCustomer = await customerCmd.SubmitPublicRequestAsync(
            new SubmitPublicSalesRequestInput("app-1", "pkg-1", "MONTHLY", 2, 49m, "USD", "EXISTING_CUSTOMER", "BUSINESS", "Acme Corp", "Owner", "cust@acme.test", null, null, null, "PUBLIC_CATALOG", tenantId.ToString(), "idem-c2"),
            authenticatedUserId: "user-cust",
            CancellationToken.None);
        Assert.Null(okCustomer.ErrorCode);
        Assert.Equal("EXISTING_CUSTOMER", repo.Items.Last().CustomerRelationship);
        Assert.Equal(tenantId.ToString(), repo.Items.Last().VerifiedTenantId);
    }

    [Fact]
    public async Task Revalidation_blocks_ineligible_package_and_price_changes()
    {
        var repo = new InMemorySalesRequestRepo();
        var onboarding = new StubOnboardingRepo
        {
            RevalidationOverride = new PackageRevalidationResultDto(
                true, true, "Nexa CRM", "PRO", "Pro", "PER_USER", "YEARLY",
                550m, 50m, 550m, "USD", 1, 100, 0, "PRICE_CHANGED", "Price updated to USD 550.00.")
        };
        var cmd = CreateCommand(repo, onboarding, new StubAuthTenantRepo());

        var priceChanged = await cmd.SubmitPublicRequestAsync(
            new SubmitPublicSalesRequestInput("app-1", "pkg-1", "YEARLY", 5, 490m, "USD", "NEW_CUSTOMER", "BUSINESS", "Acme", "Jane", "price@acme.test", null, null, null, "PUBLIC_CATALOG", null, "idem-pc"),
            null,
            CancellationToken.None);
        Assert.Equal("PRICE_CHANGED", priceChanged.ErrorCode);

        onboarding.RevalidationOverride = new PackageRevalidationResultDto(
            false, false, null, null, null, null, "MONTHLY", null, null, null, "USD", 1, 0, 0,
            "APPLICATION_NOT_ELIGIBLE", "Not approved for public display.");
        var ineligible = await cmd.SubmitPublicRequestAsync(
            new SubmitPublicSalesRequestInput("app-draft", "pkg-1", "MONTHLY", 1, 49m, "USD", "NEW_CUSTOMER", "INDIVIDUAL", null, "Jane", "inelig@acme.test", null, null, null, "PUBLIC_CATALOG", null, "idem-in"),
            null,
            CancellationToken.None);
        Assert.Equal("APPLICATION_NOT_ELIGIBLE", ineligible.ErrorCode);
    }

    [Fact]
    public async Task Admin_lifecycle_enforces_transitions_rejection_reason_and_downstream_link_before_conversion()
    {
        var tenantId = Guid.NewGuid();
        var repo = new InMemorySalesRequestRepo();
        var onboarding = new StubOnboardingRepo
        {
            Subscribers = new[] { new SubscriberDto("sub-1", "owner-1", null, null, "ORGANIZATION", "Acme", "Acme Corp", "jane@acme.test", "ACTIVE", null, null, null, DateTime.UtcNow, DateTime.UtcNow) }
        };
        var authRepo = new StubAuthTenantRepo
        {
            UserTenants = new[] { new OnboardingTenantDto(tenantId, "sub-1", "owner-1", null, null, "ACME", "Acme Corp", "ACTIVE", null, null, null, DateTime.UtcNow, DateTime.UtcNow) }
        };
        var cmd = CreateCommand(repo, onboarding, authRepo);

        var created = await cmd.SubmitPublicRequestAsync(
            new SubmitPublicSalesRequestInput("app-1", "pkg-1", "MONTHLY", 5, 49m, "USD", "NEW_CUSTOMER", "BUSINESS", "Acme", "Jane", "flow@acme.test", null, null, null, "PUBLIC_CATALOG", null, "idem-flow"),
            null,
            CancellationToken.None);
        var id = created.Data!.Id;

        // Direct NEW -> QUALIFIED or NEW -> CONVERTED rejected
        Assert.Equal("INVALID_STATUS_TRANSITION", (await cmd.UpdateStatusAsync(id, new UpdateSalesRequestStatusInput("QUALIFIED", null, null), "admin-1", CancellationToken.None)).ErrorCode);
        Assert.Equal("INVALID_STATUS_TRANSITION", (await cmd.UpdateStatusAsync(id, new UpdateSalesRequestStatusInput("CONVERTED", null, null), "admin-1", CancellationToken.None)).ErrorCode);

        // REJECTED without reason rejected
        Assert.Equal("REJECTION_REASON_REQUIRED", (await cmd.UpdateStatusAsync(id, new UpdateSalesRequestStatusInput("REJECTED", "", null), "admin-1", CancellationToken.None)).ErrorCode);

        // Valid progression: NEW -> IN_REVIEW -> QUALIFIED
        Assert.Null((await cmd.UpdateStatusAsync(id, new UpdateSalesRequestStatusInput("IN_REVIEW", null, "Reviewing"), "admin-1", CancellationToken.None)).ErrorCode);
        Assert.Null((await cmd.UpdateStatusAsync(id, new UpdateSalesRequestStatusInput("QUALIFIED", null, "Qualified lead"), "admin-1", CancellationToken.None)).ErrorCode);

        // Convert before linking customer/tenant fails
        Assert.Equal("DOWNSTREAM_LINK_REQUIRED", (await cmd.ConvertAsync(id, new ConvertSalesRequestInput(null), "admin-1", CancellationToken.None)).ErrorCode);

        // Link verified customer + tenant, then convert succeeds
        var linked = await cmd.LinkCustomerAsync(id, new LinkSalesRequestCustomerInput("sub-1", tenantId.ToString(), "Verified"), "admin-1", CancellationToken.None);
        Assert.Null(linked.ErrorCode);

        var converted = await cmd.ConvertAsync(id, new ConvertSalesRequestInput("Converted after linking"), "admin-1", CancellationToken.None);
        Assert.Null(converted.ErrorCode);
        Assert.Equal("CONVERTED", converted.Data!.Status);
    }

    [Fact]
    public async Task Email_lookup_returns_exact_not_found_message_and_supported_providers_when_found()
    {
        var loginRepo = new StubLoginLookupRepo();
        var cmd = new ValidateCredentialsCommand(loginRepo, new StubPasswordVerifier());

        var missing = await cmd.LookupEmailAsync("missing@example.test", new[] { "google" }, CancellationToken.None);
        Assert.False(missing.Found);
        Assert.Equal("Email not found. Check your email or continue as a new customer.", missing.Message);

        var found = await cmd.LookupEmailAsync("existing@example.test", new[] { "google", "microsoft-entra-id" }, CancellationToken.None);
        Assert.True(found.Found);
        Assert.True(found.HasPassword);
        Assert.Contains("google", found.Providers);
    }

    [Fact]
    public async Task Submitting_sales_request_publishes_notification_once_and_swallows_transport_failures()
    {
        var published = new List<SalesRequestDto>();
        var repo = new InMemorySalesRequestRepo();
        var cmd = new SalesRequestCommand(
            repo,
            new StubOnboardingRepo(),
            new StubAuthTenantRepo(),
            null,
            new StubEventPublisher(req =>
            {
                published.Add(req);
                throw new HttpRequestException("NexaNotify temporarily unreachable");
            }));

        var input = new SubmitPublicSalesRequestInput(
            "app-1", "pkg-1", "MONTHLY", 3, 49m, "USD",
            "NEW_CUSTOMER", "BUSINESS", "Notify Test Corp", "Sam", "sam@notify.test",
            null, null, "Need onboarding", "PUBLIC_CATALOG", null, "idem-notify-1");

        // First submission publishes event and succeeds even if transport throws
        var first = await cmd.SubmitPublicRequestAsync(input, null, CancellationToken.None);
        Assert.Null(first.ErrorCode);
        Assert.Single(published);
        Assert.Equal("SRQ-2026-0001", published[0].RequestNumber);

        // Idempotent duplicate replay must NOT re-publish notification
        var replay = await cmd.SubmitPublicRequestAsync(input, null, CancellationToken.None);
        Assert.Null(replay.ErrorCode);
        Assert.Single(published);
    }

    private sealed class StubEventPublisher(Action<SalesRequestDto> onPublish) : ISalesRequestEventPublisher
    {
        public Task PublishSalesRequestSubmittedAsync(SalesRequestDto request, CancellationToken cancellationToken)
        {
            onPublish(request);
            return Task.CompletedTask;
        }
    }

    private static SalesRequestCommand CreateCommand(
        ISalesRequestRepository repo,
        ISubscriberOnboardingRepository onboarding,
        IAuthTenantRepository authTenants) =>
        new(repo, onboarding, authTenants);

    private sealed class StubPasswordVerifier : IPasswordVerifier
    {
        public bool Verify(string password, string passwordHash) => true;
    }

    private sealed class StubLoginLookupRepo : ILoginRepository
    {
        public Task<LoginRecord?> FindByEmailAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult<LoginRecord?>(null);
        public Task UpdateLastLoginAsync(string userId, DateTime lastLoginAt, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RecordLoginAuditAsync(string? userId, string action, DateTime occurredAt, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<EmailLookupRecord?> LookupEmailAuthMethodsAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
            Task.FromResult(normalizedEmail == "existing@example.test"
                ? new EmailLookupRecord(true, new[] { "google" })
                : null);
    }

    private sealed class InMemorySalesRequestRepo : ISalesRequestRepository
    {
        public List<SalesRequestDto> Items { get; } = new();
        public string? SuggestedSubscriberId { get; set; }
        private int seq;

        public Task<SalesRequestDto?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
            Task.FromResult(Items.FirstOrDefault(i => i.InternalNotes == $"__idem:{idempotencyKey}"));

        public Task<SalesRequestDto?> FindOpenDuplicateAsync(string normalizedEmail, string applicationId, string packageId, string billingCycle, CancellationToken cancellationToken) =>
            Task.FromResult(Items.FirstOrDefault(i =>
                i.ContactEmail.Equals(normalizedEmail, StringComparison.OrdinalIgnoreCase) &&
                i.ApplicationId == applicationId &&
                i.PackageId == packageId &&
                i.BillingCycle == billingCycle &&
                i.Status is "NEW" or "IN_REVIEW" or "NEEDS_INFORMATION" or "QUALIFIED"));

        public Task<string?> FindSuggestedSubscriberIdByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
            Task.FromResult(SuggestedSubscriberId);

        public Task<SalesRequestDto> CreateAsync(CreateSalesRequestPersistenceRecord r, string actorId, CancellationToken cancellationToken)
        {
            seq++;
            var dto = new SalesRequestDto(
                Guid.NewGuid().ToString(), $"SRQ-2026-{seq:D4}",
                r.ApplicationId, r.ApplicationCode, r.ApplicationName,
                r.PackageId, r.PackageCode, r.PackageName,
                r.BillingCycle, r.PricingModel, r.RequestedSeats, r.QuotedPrice, r.Currency,
                r.CustomerMode, r.AccountType, r.BusinessName, r.ContactName, r.ContactEmail, r.ContactPhone, r.ContactDetails, r.Notes,
                r.Source, r.CustomerRelationship, r.VerifiedUserId, null, r.VerifiedSubscriberId, r.VerifiedTenantId, null,
                r.SuggestedSubscriberId, r.SuggestedTenantId, "NEW", null, null,
                r.IdempotencyKey is null ? null : $"__idem:{r.IdempotencyKey}",
                null, null, null, null, null, null, DateTime.UtcNow, DateTime.UtcNow);
            Items.Add(dto);
            return Task.FromResult(dto);
        }

        public Task<SalesRequestPagedResultDto> ListAsync(SalesRequestListQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new SalesRequestPagedResultDto(Items, query.Page, query.PageSize, Items.Count, 1));

        public Task<SalesRequestDto?> GetByIdAsync(string id, CancellationToken cancellationToken) =>
            Task.FromResult(Items.FirstOrDefault(i => i.Id == id));

        public Task<IReadOnlyCollection<ApprovalHistoryDto>> ListAuditHistoryAsync(string requestId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<ApprovalHistoryDto>>(Array.Empty<ApprovalHistoryDto>());

        public Task<SalesRequestDto?> AssignAsync(string id, string? assignedToUserId, string actorId, CancellationToken cancellationToken) =>
            UpdateItem(id, item => item with { AssignedToUserId = assignedToUserId });

        public Task<SalesRequestDto?> AddNoteAsync(string id, string note, string actorId, CancellationToken cancellationToken) =>
            UpdateItem(id, item => item with { InternalNotes = note });

        public Task<SalesRequestDto?> RecordContactAsync(string id, DateTime lastContactedAt, DateTime? nextFollowUpAt, string? summary, string actorId, CancellationToken cancellationToken) =>
            UpdateItem(id, item => item with { LastContactedAt = lastContactedAt, NextFollowUpAt = nextFollowUpAt });

        public Task<SalesRequestDto?> UpdateStatusAsync(string id, string targetStatus, string? rejectionReason, string? comments, string actorId, CancellationToken cancellationToken) =>
            UpdateItem(id, item => item with { Status = targetStatus, RejectionReason = rejectionReason ?? item.RejectionReason });

        public Task<SalesRequestDto?> LinkCustomerAsync(string id, string? subscriberId, string? tenantId, string? accessRequestId, string relationship, string? comments, string actorId, CancellationToken cancellationToken) =>
            UpdateItem(id, item => item with
            {
                VerifiedSubscriberId = subscriberId ?? item.VerifiedSubscriberId,
                VerifiedTenantId = tenantId ?? item.VerifiedTenantId,
                ConvertedSubscriberId = subscriberId ?? item.ConvertedSubscriberId,
                ConvertedTenantId = tenantId ?? item.ConvertedTenantId,
                ConvertedAccessRequestId = accessRequestId ?? item.ConvertedAccessRequestId,
                CustomerRelationship = relationship
            });

        public Task<SalesRequestDto?> MarkConvertedAsync(string id, string? subscriberId, string? tenantId, string? accessRequestId, string? comments, string actorId, CancellationToken cancellationToken) =>
            UpdateItem(id, item => item with { Status = "CONVERTED", ConvertedSubscriberId = subscriberId, ConvertedTenantId = tenantId });

        private Task<SalesRequestDto?> UpdateItem(string id, Func<SalesRequestDto, SalesRequestDto> transform)
        {
            var idx = Items.FindIndex(i => i.Id == id);
            if (idx < 0) return Task.FromResult<SalesRequestDto?>(null);
            Items[idx] = transform(Items[idx]);
            return Task.FromResult<SalesRequestDto?>(Items[idx]);
        }
    }

    private sealed class StubOnboardingRepo : ISubscriberOnboardingRepository
    {
        public IReadOnlyCollection<SubscriberDto> Subscribers { get; set; } = Array.Empty<SubscriberDto>();
        public PackageRevalidationResultDto? RevalidationOverride { get; set; }

        public Task<PackageRevalidationResultDto> RevalidatePackageAsync(RevalidateSubscriptionPackageRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(RevalidationOverride ?? new PackageRevalidationResultDto(
                true, false, "Nexa CRM", "PRO", "Pro Plan", "PER_USER",
                request.BillingCycle ?? "MONTHLY",
                request.BillingCycle == "YEARLY" ? 490m : 49m,
                49m, 490m, "USD", 1, 100, 14, null, null));

        public Task<IReadOnlyCollection<SubscriberDto>> ListSubscribersAsync(string? ownerUserId, string? status, CancellationToken cancellationToken) =>
            Task.FromResult(Subscribers);
        public Task<SubscriberDto?> GetSubscriberByIdAsync(string subscriberId, CancellationToken cancellationToken) =>
            Task.FromResult(Subscribers.FirstOrDefault(s => s.Id == subscriberId));
        public Task<IReadOnlyCollection<EligibleApplicationDto>> ListEligibleApplicationsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<EligibleApplicationDto>>(Array.Empty<EligibleApplicationDto>());
        public Task<OnboardingOperationResult<SubscriberDto>> CreateSubscriberAsync(string ownerUserId, string subscriberType, string displayName, string? organizationName, string contactEmail, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<SubscriberDto>> DecideSubscriberAsync(string subscriberId, bool approve, string actorId, string? comments, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task RecordApprovalHistoryAsync(string entityType, string entityId, string? tenantId, string? applicationId, string action, string? previousStatus, string newStatus, string actorUserId, string? comments, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyCollection<ApprovalHistoryDto>> ListApprovalHistoryAsync(string? entityType, string? entityId, string? tenantId, int limit, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<ApprovalHistoryDto>>(Array.Empty<ApprovalHistoryDto>());
        public Task<OnboardingOperationResult<IReadOnlyCollection<PendingApplicationAccessRequestDto>>> SubmitApplicationRequestsAsync(string tenantId, string subscriberOwnerUserId, IReadOnlyCollection<ApplicationSelectionRequest> applications, string actorId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<PendingApplicationAccessRequestDto>> ListApplicationRequestsAsync(string? status, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<PendingApplicationAccessRequestDto>>(Array.Empty<PendingApplicationAccessRequestDto>());
        public Task<OnboardingOperationResult<PendingApplicationAccessRequestDto>> ApproveApplicationRequestAsync(string requestId, string? tenantOwnerUserId, bool isTenantActive, string actorId, string? comments, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<PendingApplicationAccessRequestDto>> RejectApplicationRequestAsync(string requestId, string actorId, string? comments, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<ApplicationAllocationDto>> AllocateTenantUserToApplicationAsync(string tenantId, string applicationId, string targetUserId, string? roleCode, DateTime? allocationEnd, string actorId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<IReadOnlyDictionary<string, IReadOnlyCollection<string>>> ListTenantAllocatedApplicationsByUserAsync(string tenantId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyDictionary<string, IReadOnlyCollection<string>>>(new Dictionary<string, IReadOnlyCollection<string>>());
        public Task<IReadOnlyCollection<DashboardApplicationDto>> ListDashboardApplicationsAsync(string userId, IReadOnlyCollection<OnboardingTenantDto> userTenants, IReadOnlySet<Guid> adminTenantIds, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<DashboardApplicationDto>>(Array.Empty<DashboardApplicationDto>());
        public Task<LaunchAuthorizationResult> AuthorizeLaunchAsync(string userId, OnboardingTenantDto tenant, string applicationId, CancellationToken cancellationToken) => throw new NotImplementedException();
    }

    private sealed class StubAuthTenantRepo : IAuthTenantRepository
    {
        public IReadOnlyCollection<OnboardingTenantDto> UserTenants { get; set; } = Array.Empty<OnboardingTenantDto>();

        public Task<AuthIdentitySummary?> GetUserByIdAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult<AuthIdentitySummary?>(new AuthIdentitySummary(userId, "cust@acme.test", "Verified User", "ACTIVE"));
        public Task<AuthIdentitySummary?> FindUserByEmailOrIdAsync(string emailOrUserId, CancellationToken cancellationToken) => Task.FromResult<AuthIdentitySummary?>(null);
        public Task<IReadOnlyDictionary<string, AuthIdentitySummary>> GetUsersByIdsAsync(IEnumerable<string> userIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, AuthIdentitySummary>>(new Dictionary<string, AuthIdentitySummary>());
        public Task<IReadOnlyCollection<OnboardingTenantDto>> ListTenantsAsync(string? ownerUserId, string? subscriberId, string? status, CancellationToken cancellationToken) =>
            Task.FromResult(UserTenants);
        public Task<IReadOnlyCollection<OnboardingTenantDto>> ListTenantsForUserAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(UserTenants);
        public Task<OnboardingTenantDto?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(UserTenants.FirstOrDefault(t => t.Id == tenantId));
        public Task<OnboardingOperationResult<OnboardingTenantDto>> CreateTenantAsync(CreateAuthTenantRecord request, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<OnboardingTenantDto>> UpdateTenantApprovalStatusAsync(Guid tenantId, string targetStatus, string actorId, string? reviewNotes, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<bool> IsTenantAdminAsync(Guid tenantId, string userId, CancellationToken cancellationToken) => Task.FromResult(true);
        public Task<IReadOnlyCollection<Guid>> GetActiveAdminTenantIdsAsync(string userId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<Guid>>(Array.Empty<Guid>());
        public Task<bool> IsActiveTenantMemberAsync(Guid tenantId, string userId, CancellationToken cancellationToken) => Task.FromResult(true);
        public Task<IReadOnlyCollection<TenantMemberDto>> ListTenantMembersAsync(Guid tenantId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<TenantMemberDto>>(Array.Empty<TenantMemberDto>());
        public Task<OnboardingOperationResult<TenantMemberDto>> InviteMemberAsync(Guid tenantId, string targetUserId, string? roleCode, string actorId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<OnboardingOperationResult<TenantMemberDto>> ApproveMemberAsync(Guid tenantId, string targetUserId, string? roleCode, string actorId, CancellationToken cancellationToken) => throw new NotImplementedException();
    }
}
