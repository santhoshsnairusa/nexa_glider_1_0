using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NexaService.Application.Features.Apps;
using NexaService.Infrastructure;
using NexaService.Infrastructure.Persistence.Apps;
using NexaService.Infrastructure.Persistence.Auth;

namespace NexaService.IntegrationTests;

public class ApplicationStatusWorkflowTests
{
    [Fact]
    public async Task Create_defaults_blank_status_to_draft_and_allows_only_draft_or_active()
    {
        var repository = new CapturingRegistrationRepository();
        var command = new ApplicationRegistrationCommand(repository);
        var ownerId = Guid.NewGuid().ToString();

        var defaultResult = await command.ExecuteAsync(
            new RegisterApplicationRequest("Default App", "PROJECT", null, null, null, ownerId, null),
            ownerId,
            CancellationToken.None);
        Assert.Null(defaultResult.ErrorCode);
        Assert.Equal("DRAFT", repository.LastRequest?.Status);

        var activeResult = await command.ExecuteAsync(
            new RegisterApplicationRequest("Active App", "PROJECT", null, null, null, ownerId, "active"),
            ownerId,
            CancellationToken.None);
        Assert.Null(activeResult.ErrorCode);
        Assert.Equal("ACTIVE", repository.LastRequest?.Status);

        foreach (var disallowed in new[] { "PUBLISHED", "SUSPENDED", "DISABLED", "RETIRED", "ARCHIVED" })
        {
            var rejected = await command.ExecuteAsync(
                new RegisterApplicationRequest("Blocked App", "PROJECT", null, null, null, ownerId, disallowed),
                ownerId,
                CancellationToken.None);
            Assert.Equal("INVALID_STATUS", rejected.ErrorCode);
        }
    }

    [Theory]
    [InlineData("DRAFT", "DRAFT", true)]
    [InlineData("DRAFT", "ACTIVE", true)]
    [InlineData("DRAFT", "PUBLISHED", false)]
    [InlineData("DRAFT", "SUSPENDED", false)]
    [InlineData("DRAFT", "DISABLED", false)]
    [InlineData("DRAFT", "RETIRED", false)]
    [InlineData("DRAFT", "ARCHIVED", false)]
    [InlineData("ACTIVE", "ACTIVE", true)]
    [InlineData("ACTIVE", "PUBLISHED", true)]
    [InlineData("ACTIVE", "SUSPENDED", true)]
    [InlineData("ACTIVE", "DRAFT", false)]
    [InlineData("ACTIVE", "DISABLED", false)]
    [InlineData("ACTIVE", "RETIRED", false)]
    [InlineData("ACTIVE", "ARCHIVED", false)]
    [InlineData("PUBLISHED", "ACTIVE", true)]
    [InlineData("PUBLISHED", "SUSPENDED", true)]
    [InlineData("PUBLISHED", "DISABLED", true)]
    [InlineData("PUBLISHED", "RETIRED", true)]
    [InlineData("PUBLISHED", "ARCHIVED", true)]
    [InlineData("PUBLISHED", "DRAFT", false)]
    [InlineData("SUSPENDED", "ACTIVE", true)]
    [InlineData("SUSPENDED", "DISABLED", true)]
    [InlineData("SUSPENDED", "RETIRED", true)]
    [InlineData("SUSPENDED", "ARCHIVED", true)]
    [InlineData("SUSPENDED", "DRAFT", false)]
    [InlineData("SUSPENDED", "PUBLISHED", false)]
    [InlineData("DISABLED", "ACTIVE", true)]
    [InlineData("DISABLED", "RETIRED", true)]
    [InlineData("DISABLED", "ARCHIVED", true)]
    [InlineData("DISABLED", "DRAFT", false)]
    [InlineData("RETIRED", "ARCHIVED", true)]
    [InlineData("RETIRED", "ACTIVE", false)]
    [InlineData("ARCHIVED", "ARCHIVED", true)]
    [InlineData("ARCHIVED", "ACTIVE", false)]
    public void Status_workflow_validates_transitions(string currentStatus, string targetStatus, bool expectedAllowed)
    {
        Assert.Equal(expectedAllowed, ApplicationStatusWorkflow.CanTransition(currentStatus, targetStatus));
    }

    [Fact]
    public async Task Update_rejects_unauthorized_actor_and_invalid_transitions_without_persisting()
    {
        var actorId = Guid.NewGuid().ToString();
        var appsRepo = new StubAppRepo("app-1", "DRAFT");
        var deniedAuth = new StubAuthRepo(ApplicationAdminScopeKind.None);
        var deniedCommand = new ApplicationManagementCommand(appsRepo, deniedAuth);

        var forbidden = await deniedCommand.UpdateApplicationAsync(
            actorId,
            new[] { "USER" },
            "app-1",
            new UpdateApplicationRequest(Name: "App", Status: "ACTIVE"),
            CancellationToken.None);
        Assert.Equal("FORBIDDEN", forbidden.ErrorCode);
        Assert.False(appsRepo.Updated);

        var adminAuth = new StubAuthRepo(ApplicationAdminScopeKind.PlatformAdmin);
        var adminCommand = new ApplicationManagementCommand(appsRepo, adminAuth);

        var invalidTransition = await adminCommand.UpdateApplicationAsync(
            actorId,
            new[] { "PLATFORM_SUPER_ADMIN" },
            "app-1",
            new UpdateApplicationRequest(Name: "App", Status: "PUBLISHED"),
            CancellationToken.None);
        Assert.Equal("INVALID_STATUS_TRANSITION", invalidTransition.ErrorCode);
        Assert.False(appsRepo.Updated);

        var validTransition = await adminCommand.UpdateApplicationAsync(
            actorId,
            new[] { "PLATFORM_SUPER_ADMIN" },
            "app-1",
            new UpdateApplicationRequest(Name: "App", Status: "ACTIVE"),
            CancellationToken.None);
        Assert.Null(validTransition.ErrorCode);
        Assert.Equal("ACTIVE", validTransition.Data!.Status);
        Assert.True(appsRepo.Updated);
    }

    [Fact]
    public async Task Update_blocks_publishing_until_status_is_active_and_validates_owner_reassignment()
    {
        var actorId = Guid.NewGuid().ToString();
        var eligibleOwnerId = Guid.NewGuid().ToString();
        var unauthorizedOwnerId = Guid.NewGuid().ToString();
        var appsRepo = new StubAppRepo("app-1", "DRAFT");
        var authRepo = new StubAuthRepo(
            ApplicationAdminScopeKind.PlatformAdmin,
            eligibleUserIds: new[] { actorId, eligibleOwnerId },
            profiles: new Dictionary<string, SelectableApplicationUserDto>(StringComparer.Ordinal)
            {
                [eligibleOwnerId] = new(eligibleOwnerId, "NEX-2", "new.owner@nexa.test", "New Owner", "New", "Owner", "ACTIVE")
            });
        var command = new ApplicationManagementCommand(appsRepo, authRepo);

        // Cannot publish while DRAFT
        var publishDraft = await command.UpdateApplicationAsync(
            actorId,
            new[] { "PLATFORM_SUPER_ADMIN" },
            "app-1",
            new UpdateApplicationRequest(PublicationStatus: "PUBLISHED"),
            CancellationToken.None);
        Assert.Equal("INVALID_PUBLICATION_STATUS_STATE", publishDraft.ErrorCode);
        Assert.False(appsRepo.Updated);

        // Cannot assign unauthorized owner
        var badOwner = await command.UpdateApplicationAsync(
            actorId,
            new[] { "PLATFORM_SUPER_ADMIN" },
            "app-1",
            new UpdateApplicationRequest(OwnerId: unauthorizedOwnerId),
            CancellationToken.None);
        Assert.Equal("UNAUTHORIZED_OWNER_SELECTION", badOwner.ErrorCode);
        Assert.False(appsRepo.Updated);

        // Activating status + publishing + changing to eligible owner succeeds and enriches owner name/email
        var ok = await command.UpdateApplicationAsync(
            actorId,
            new[] { "PLATFORM_SUPER_ADMIN" },
            "app-1",
            new UpdateApplicationRequest(Status: "ACTIVE", PublicationStatus: "PUBLISHED", OwnerId: eligibleOwnerId),
            CancellationToken.None);
        Assert.Null(ok.ErrorCode);
        Assert.Equal("ACTIVE", ok.Data!.Status);
        Assert.Equal(eligibleOwnerId, ok.Data.OwnerId);
        Assert.Equal("new.owner@nexa.test", ok.Data.OwnerEmail);
        Assert.Equal("New Owner", ok.Data.OwnerDisplayName);
    }

    [LookupDatabaseFact]
    public async Task Postgres_status_transitions_persist_and_record_status_change_audit_history()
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
            var platformAdminId = await authDb.UserRoleAssignments
                .AsNoTracking()
                .Where(a => a.ScopeType == "PLATFORM" && a.Status == "ACTIVE" && a.RevokedAt == null)
                .Select(a => a.UserId)
                .FirstAsync();

            var appId = Guid.NewGuid().ToString();
            appsDb.Applications.Add(new AppApplication
            {
                Id = appId,
                Code = $"NEX-STW-{suffix.ToUpperInvariant()}",
                Name = $"Status Workflow {suffix}",
                Status = "DRAFT",
                PublicationStatus = "DRAFT",
                ClientId = Guid.NewGuid().ToString(),
                OwnerId = platformAdminId,
                CreatedBy = platformAdminId,
                UpdatedBy = platformAdminId,
                CreatedAt = now,
                UpdatedAt = now,
                Type = "PROJECT",
                AllowSelfSubscribe = true
            });
            await appsDb.SaveChangesAsync();

            var command = new ApplicationManagementCommand(
                new ApplicationManagementRepository(appsDb),
                new ApplicationUserScopeAuthRepository(authDb));

            // Invalid DRAFT -> PUBLISHED is rejected
            var bad = await command.UpdateApplicationAsync(
                platformAdminId,
                new[] { "PLATFORM_SUPER_ADMIN" },
                appId,
                new UpdateApplicationRequest(Status: "PUBLISHED"),
                CancellationToken.None);
            Assert.Equal("INVALID_STATUS_TRANSITION", bad.ErrorCode);

            // Valid chain: DRAFT -> ACTIVE -> SUSPENDED -> DISABLED -> RETIRED -> ARCHIVED
            foreach (var nextStatus in new[] { "ACTIVE", "SUSPENDED", "DISABLED", "RETIRED", "ARCHIVED" })
            {
                var result = await command.UpdateApplicationAsync(
                    platformAdminId,
                    new[] { "PLATFORM_SUPER_ADMIN" },
                    appId,
                    new UpdateApplicationRequest(Status: nextStatus),
                    CancellationToken.None);
                Assert.Null(result.ErrorCode);
                Assert.Equal(nextStatus, result.Data!.Status);
            }

            // Terminal ARCHIVED -> ACTIVE is rejected
            var terminalBlocked = await command.UpdateApplicationAsync(
                platformAdminId,
                new[] { "PLATFORM_SUPER_ADMIN" },
                appId,
                new UpdateApplicationRequest(Status: "ACTIVE"),
                CancellationToken.None);
            Assert.Equal("INVALID_STATUS_TRANSITION", terminalBlocked.ErrorCode);

            // Verify status-change audit history entries
            var statusAudits = await appsDb.CatalogAuditLogs
                .AsNoTracking()
                .Where(log => log.EntityType == "APPLICATION" && log.EntityId == appId && log.Action == "STATUS_CHANGE")
                .OrderBy(log => log.CreatedAt)
                .ToListAsync();

            Assert.Equal(5, statusAudits.Count);
            var firstDetails = statusAudits[0].Details!.Value;
            Assert.Equal("DRAFT", firstDetails.GetProperty("previousStatus").GetString());
            Assert.Equal("ACTIVE", firstDetails.GetProperty("newStatus").GetString());
            var lastDetails = statusAudits[^1].Details!.Value;
            Assert.Equal("RETIRED", lastDetails.GetProperty("previousStatus").GetString());
            Assert.Equal("ARCHIVED", lastDetails.GetProperty("newStatus").GetString());
        }
        finally
        {
            await appsTx.RollbackAsync();
            await authTx.RollbackAsync();
        }
    }

    private sealed class CapturingRegistrationRepository : IApplicationRegistrationRepository
    {
        public RegisterApplicationRequest? LastRequest { get; private set; }

        public Task<ApplicationRegistrationResult> RegisterAsync(RegisterApplicationRequest request, string creatorId, CancellationToken cancellationToken)
        {
            LastRequest = request;
            var now = DateTime.UtcNow;
            return Task.FromResult(new ApplicationRegistrationResult(
                new RegisteredApplicationDto(
                    Guid.NewGuid().ToString(), "NEX-PRJ-00001", request.Name, request.Description,
                    request.Url, request.Logo, request.Status ?? "DRAFT", Guid.NewGuid().ToString(),
                    request.OwnerId!, request.Type, creatorId, creatorId, now, now),
                null));
        }
    }

    private sealed class StubAppRepo : IApplicationManagementRepository
    {
        private ApplicationDetailsDto app;
        public bool Updated { get; private set; }

        public StubAppRepo(string id, string status)
        {
            var now = DateTime.UtcNow;
            app = new ApplicationDetailsDto(id, "NEX-PRJ-00001", "App", null, null, null, null, "PROJECT", null,
                null, null, null, status, "DRAFT", false, "owner-1", "owner-1", "owner-1", now, now);
        }

        public Task<IReadOnlyCollection<ApplicationDetailsDto>> ListApplicationsAsync(string? search, IReadOnlyCollection<string>? allowedApplicationIds, IReadOnlyCollection<string>? allowedApplicationCodes, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<ApplicationDetailsDto>>(new[] { app });

        public Task<ApplicationDetailsDto?> GetByIdAsync(string applicationId, CancellationToken cancellationToken)
            => Task.FromResult<ApplicationDetailsDto?>(app.Id == applicationId ? app : null);

        public Task<string?> GetCodeByIdAsync(string applicationId, CancellationToken cancellationToken)
            => Task.FromResult<string?>(app.Id == applicationId ? app.Code : null);

        public Task<ApplicationScopeContextDto?> GetApplicationContextAsync(string applicationId, CancellationToken cancellationToken)
            => Task.FromResult<ApplicationScopeContextDto?>(app.Id == applicationId
                ? new ApplicationScopeContextDto(app, Array.Empty<ApplicationActiveSubscriptionSummary>(), Array.Empty<ApplicationActiveAllocationSummary>(), Array.Empty<ApplicationUserDto>())
                : null);

        public Task<ApplicationDetailsDto?> UpdateWithUsersAsync(string applicationId, UpdateApplicationRequest request, string actorId, IReadOnlyCollection<string>? userIdsToAdd, IReadOnlyCollection<string>? userIdsToRemove, string? auditTenantId, CancellationToken cancellationToken)
        {
            Updated = true;
            app = app with
            {
                Status = request.Status ?? app.Status,
                Name = request.Name ?? app.Name,
                OwnerId = request.OwnerId ?? app.OwnerId,
                PublicationStatus = request.PublicationStatus ?? app.PublicationStatus
            };
            return Task.FromResult<ApplicationDetailsDto?>(app);
        }
    }

    private sealed class StubAuthRepo : IApplicationUserScopeAuthRepository
    {
        private readonly ApplicationAdminScopeKind scopeKind;
        private readonly HashSet<string> eligibleUserIds;
        private readonly Dictionary<string, SelectableApplicationUserDto> profiles;

        public StubAuthRepo(
            ApplicationAdminScopeKind scopeKind,
            IEnumerable<string>? eligibleUserIds = null,
            Dictionary<string, SelectableApplicationUserDto>? profiles = null)
        {
            this.scopeKind = scopeKind;
            this.eligibleUserIds = new HashSet<string>(eligibleUserIds ?? Array.Empty<string>(), StringComparer.Ordinal);
            this.profiles = profiles ?? new Dictionary<string, SelectableApplicationUserDto>(StringComparer.Ordinal);
        }

        public Task<AdministeredApplicationsDto> GetAdministeredApplicationsAsync(string actorId, IReadOnlyCollection<string> jwtRoles, CancellationToken cancellationToken)
            => Task.FromResult(new AdministeredApplicationsDto(true, scopeKind == ApplicationAdminScopeKind.PlatformAdmin, Array.Empty<string>(), Array.Empty<string>()));

        public Task<IReadOnlyCollection<string>> ResolveApplicationAdminRoleIdsAsync(IReadOnlyCollection<string> matchedAuthApplicationIds, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<string>>(Array.Empty<string>());

        public Task<ActorApplicationScopeDto> ResolveActorScopeAsync(string actorId, IReadOnlyCollection<string> jwtRoles, string applicationId, string applicationCode, IReadOnlyCollection<string> activeSubscribedTenantIds, IReadOnlyCollection<string> actorAdminAllocationTenantIds, CancellationToken cancellationToken)
            => Task.FromResult(new ActorApplicationScopeDto(scopeKind, Array.Empty<string>(), new[] { applicationId }));

        public Task<IReadOnlySet<string>> ResolvePlatformEligibleUserIdsAsync(IReadOnlyCollection<string> matchedAuthApplicationIds, IReadOnlyCollection<string> activeSubscribedTenantIds, IReadOnlyCollection<string> activeSubscriptionIds, IReadOnlyCollection<string> subscriberUserIds, IReadOnlyCollection<string> appAdminAllocationUserIds, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlySet<string>>(eligibleUserIds);

        public Task<IReadOnlySet<string>> ResolveApplicationAdminEligibleUserIdsAsync(IReadOnlyCollection<string> matchedAuthApplicationIds, IReadOnlyCollection<string> permittedTenantIds, IReadOnlyCollection<string> activeSubscriptionIds, IReadOnlyCollection<string> subscriberUserIds, IReadOnlyCollection<string> allocatedUserIdsInPermittedTenants, IReadOnlyCollection<string> existingApplicationUserIds, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlySet<string>>(eligibleUserIds);

        public Task<PagedSelectableApplicationUsersDto> SearchUsersByIdsAsync(IReadOnlyCollection<string> allowedUserIds, string? query, int page, int pageSize, CancellationToken cancellationToken)
            => Task.FromResult(new PagedSelectableApplicationUsersDto(Array.Empty<SelectableApplicationUserDto>(), page, pageSize, 0));

        public Task<IReadOnlyDictionary<string, SelectableApplicationUserDto>> GetUsersByIdsAsync(IReadOnlyCollection<string> userIds, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyDictionary<string, SelectableApplicationUserDto>>(
                userIds.Where(profiles.ContainsKey).ToDictionary(id => id, id => profiles[id], StringComparer.Ordinal));
    }
}
