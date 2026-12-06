using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NexaService.Infrastructure;
using NexaService.Infrastructure.Persistence.Auth;
using NexaService.Infrastructure.Persistence.Apps;
using Microsoft.IdentityModel.Tokens;
using NexaService.Api.Authorization;
using NexaService.Api.Controllers;
using NexaService.Application.Features.Auth.Commands;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;
using NexaService.Application.Features.Apps;

namespace NexaService.IntegrationTests;

public class DatabaseFoundationTests
{
    [Fact]
    public void Infrastructure_registers_separate_database_contexts()
    {
        var configuration = new ConfigurationManager();
        var services = new ServiceCollection();

        services.AddNexaInfrastructure(configuration);

        Assert.NotNull(services.FirstOrDefault(d => d.ServiceType == typeof(AuthDbContext)));
        Assert.NotNull(services.FirstOrDefault(d => d.ServiceType == typeof(AppsDbContext)));
    }

    [Fact]
    public void Context_models_use_existing_schema_names()
    {
        var authOptions = new DbContextOptionsBuilder<AuthDbContext>()
            .UseNpgsql("Host=localhost;Port=5433;Database=nexaware")
            .Options;
        var appsOptions = new DbContextOptionsBuilder<AppsDbContext>()
            .UseNpgsql("Host=localhost;Port=5433;Database=nexaware")
            .Options;

        using var auth = new AuthDbContext(authOptions);
        using var apps = new AppsDbContext(appsOptions);

        Assert.All(auth.Model.GetEntityTypes(), entity => Assert.Equal("nexa_auth", entity.GetSchema()));
        Assert.All(apps.Model.GetEntityTypes(), entity => Assert.Equal("nexa_app_manager", entity.GetSchema()));
    }

    [Fact]
    public void Apps_context_models_match_existing_catalog_schema()
    {
        var options = new DbContextOptionsBuilder<AppsDbContext>()
            .UseNpgsql("Host=localhost;Port=5433;Database=nexaware")
            .Options;

        using var apps = new AppsDbContext(options);

        var tableNames = apps.Model.GetEntityTypes()
            .Select(entity => entity.GetTableName())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToHashSet(StringComparer.Ordinal);

        Assert.All(apps.Model.GetEntityTypes(), entity => Assert.Equal("nexa_app_manager", entity.GetSchema()));
        Assert.True(apps.Model.GetEntityTypes().Count() >= 25);
        Assert.Contains("Application", tableNames);
        Assert.Contains("ApplicationSubscription", tableNames);
        Assert.Contains("ApplicationFeature", tableNames);
        Assert.Contains("ApplicationPackage", tableNames);
        Assert.Contains("application_services", tableNames);
        Assert.Contains("subscription_entitlements", tableNames);
        Assert.Contains("catalog_audit_logs", tableNames);
        Assert.Contains("_SqlMigration", tableNames);
    }

    [Fact]
    public async Task Registration_endpoint_returns_created_without_live_database_writes()
    {
        var repository = new IntegrationRegistrationRepository();
        var command = new RegisterUserCommand(repository, new IntegrationPasswordHasher());
        var loginRepository = new IntegrationLoginRepository();
        var loginCommand = new ValidateCredentialsCommand(loginRepository, new IntegrationPasswordVerifier(true));
        var tokenService = new IntegrationTokenService();
        var externalLogin = new ExternalLoginCommand(new IntegrationExternalIdentityRepository(), tokenService);
        var recovery = new VerificationRecoveryCommand(new IntegrationVerificationRepository(), new IntegrationEmailSender(), new IntegrationPasswordHasher());
        var rbac = new RbacCommand(new IntegrationRbacRepository());
        var account = new AccountCommand(new IntegrationAccountRepository(), new IntegrationPasswordHasher(), new IntegrationPasswordVerifier(true));
        var audit = new AuditCommand(new IntegrationAuditService());
        var controller = new AuthController(command, loginCommand, tokenService, externalLogin, recovery, rbac, account, audit, Microsoft.Extensions.Logging.Abstractions.NullLogger<AuthController>.Instance);

        var result = await controller.Register(new RegisterUserRequest("Alex", "Morgan", "Alex Morgan", "Alex.Morgan@Example.Test", "StrongPassword123!"), CancellationToken.None);

        var created = Assert.IsType<Microsoft.AspNetCore.Mvc.ObjectResult>(result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        Assert.Equal("alex.morgan@example.test", repository.RegisteredEmail);
    }

    [Fact]
    public async Task Login_endpoint_returns_credentials_only_for_valid_active_user()
    {
        var registrationRepository = new IntegrationRegistrationRepository();
        var registrationCommand = new RegisterUserCommand(registrationRepository, new IntegrationPasswordHasher());
        var loginRepository = new IntegrationLoginRepository();
        var loginCommand = new ValidateCredentialsCommand(loginRepository, new IntegrationPasswordVerifier(true));
        var tokenService = new IntegrationTokenService();
        var externalLogin = new ExternalLoginCommand(new IntegrationExternalIdentityRepository(), tokenService);
        var recovery = new VerificationRecoveryCommand(new IntegrationVerificationRepository(), new IntegrationEmailSender(), new IntegrationPasswordHasher());
        var rbac = new RbacCommand(new IntegrationRbacRepository());
        var account = new AccountCommand(new IntegrationAccountRepository(), new IntegrationPasswordHasher(), new IntegrationPasswordVerifier(true));
        var audit = new AuditCommand(new IntegrationAuditService());
        var controller = new AuthController(registrationCommand, loginCommand, tokenService, externalLogin, recovery, rbac, account, audit, Microsoft.Extensions.Logging.Abstractions.NullLogger<AuthController>.Instance);

        var result = await controller.Login(new LoginRequest("  Alex.Morgan@Example.Test  ", "StrongPassword123!"), CancellationToken.None);

        var ok = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        Assert.Equal("alex.morgan@example.test", loginRepository.RequestedEmail);
        Assert.True(loginRepository.LastLoginUpdated);
    }

    [Fact]
    public async Task Login_endpoint_returns_generic_unauthorized_for_invalid_password()
    {
        var registrationRepository = new IntegrationRegistrationRepository();
        var registrationCommand = new RegisterUserCommand(registrationRepository, new IntegrationPasswordHasher());
        var loginRepository = new IntegrationLoginRepository();
        var loginCommand = new ValidateCredentialsCommand(loginRepository, new IntegrationPasswordVerifier(false));
        var tokenService = new IntegrationTokenService();
        var externalLogin = new ExternalLoginCommand(new IntegrationExternalIdentityRepository(), tokenService);
        var recovery = new VerificationRecoveryCommand(new IntegrationVerificationRepository(), new IntegrationEmailSender(), new IntegrationPasswordHasher());
        var rbac = new RbacCommand(new IntegrationRbacRepository());
        var account = new AccountCommand(new IntegrationAccountRepository(), new IntegrationPasswordHasher(), new IntegrationPasswordVerifier(true));
        var audit = new AuditCommand(new IntegrationAuditService());
        var controller = new AuthController(registrationCommand, loginCommand, tokenService, externalLogin, recovery, rbac, account, audit, Microsoft.Extensions.Logging.Abstractions.NullLogger<AuthController>.Instance);

        var result = await controller.Login(new LoginRequest("alex@example.test", "wrong-password"), CancellationToken.None);

        var unauthorized = Assert.IsType<Microsoft.AspNetCore.Mvc.UnauthorizedObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, unauthorized.StatusCode);
        Assert.False(loginRepository.LastLoginUpdated);
    }

    [Fact]
    public async Task Refresh_endpoint_returns_rotated_token_pair()
    {
        var registrationRepository = new IntegrationRegistrationRepository();
        var registrationCommand = new RegisterUserCommand(registrationRepository, new IntegrationPasswordHasher());
        var loginRepository = new IntegrationLoginRepository();
        var loginCommand = new ValidateCredentialsCommand(loginRepository, new IntegrationPasswordVerifier(true));
        var tokenService = new IntegrationTokenService();
        var externalLogin = new ExternalLoginCommand(new IntegrationExternalIdentityRepository(), tokenService);
        var recovery = new VerificationRecoveryCommand(new IntegrationVerificationRepository(), new IntegrationEmailSender(), new IntegrationPasswordHasher());
        var rbac = new RbacCommand(new IntegrationRbacRepository());
        var account = new AccountCommand(new IntegrationAccountRepository(), new IntegrationPasswordHasher(), new IntegrationPasswordVerifier(true));
        var audit = new AuditCommand(new IntegrationAuditService());
        var controller = new AuthController(registrationCommand, loginCommand, tokenService, externalLogin, recovery, rbac, account, audit, Microsoft.Extensions.Logging.Abstractions.NullLogger<AuthController>.Instance);

        var result = await controller.RefreshToken(new RefreshTokenRequest(Guid.NewGuid().ToString(), "refresh-proof"), CancellationToken.None);

        var ok = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
    }

    [Fact]
    public void Apps_controller_requires_apps_admin_policy()
    {
        var attributes = typeof(AppsController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
            .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>();

        Assert.Contains(attributes, attribute => attribute.Policy == "AppsAdminAccess");
    }

    [Fact]
    public void Apps_admin_authorization_accepts_valid_platform_roles()
    {
        var jwtRoles = new[] { "PLATFORM_SUPER_ADMIN", "NEXA_APPS_ADMIN" };

        Assert.True(AppsAdminAuthorization.IsAuthorized(jwtRoles,
            new[] { new AppsAdminRole("PLATFORM_SUPER_ADMIN", "PLATFORM", null) }, null, false));
        Assert.True(AppsAdminAuthorization.IsAuthorized(jwtRoles,
            new[] { new AppsAdminRole("NEXA_APPS_ADMIN", "PLATFORM", null) }, null, false));
    }

    [Fact]
    public void Legacy_identity_admin_roles_authorize_apps_manager()
    {
        Assert.True(AppsAdminAuthorization.IsAuthorized(new[] { "SUPER_ADMIN" },
            new[] { new AppsAdminRole("SUPER_ADMIN", "PLATFORM", null) }, null, false));
        Assert.True(AppsAdminAuthorization.IsAuthorized(new[] { "ADMIN" },
            new[] { new AppsAdminRole("ADMIN", "PLATFORM", null) }, null, false));
        Assert.True(AppsAdminAuthorization.IsAuthorized(new[] { "NEXA_ADMIN" },
            new[] { new AppsAdminRole("NEXA_ADMIN", "PLATFORM", null) }, null, false));
        Assert.False(AppsAdminAuthorization.IsAuthorized(new[] { "USER" },
            new[] { new AppsAdminRole("ADMIN", "PLATFORM", null) }, null, false));
    }

    [Fact]
    public void Apps_admin_authorization_rejects_invalid_or_revoked_access()
    {
        Assert.False(AppsAdminAuthorization.IsAuthorized(new[] { "USER" },
            new[] { new AppsAdminRole("NEXA_APPS_ADMIN", "APPLICATION", "app-1") }, "app-1", true));
        Assert.False(AppsAdminAuthorization.IsAuthorized(new[] { "NEXA_APPS_ADMIN" },
            new[] { new AppsAdminRole("NEXA_APPS_ADMIN", "APPLICATION", "app-2") }, "app-1", true));
        Assert.False(AppsAdminAuthorization.IsAuthorized(new[] { "NEXA_APPS_ADMIN" },
            new[] { new AppsAdminRole("NEXA_APPS_ADMIN", "APPLICATION", "app-1") }, "app-1", false));
        Assert.False(AppsAdminAuthorization.IsAuthorized(Array.Empty<string>(),
            new[] { new AppsAdminRole("PLATFORM_SUPER_ADMIN", "PLATFORM", null) }, null, false));
    }

    [Fact]
    public void Apps_admin_authorization_accepts_matching_application_scope_and_access()
    {
        Assert.True(AppsAdminAuthorization.IsAuthorized(new[] { "NEXA_APPS_ADMIN" },
            new[] { new AppsAdminRole("NEXA_APPS_ADMIN", "APPLICATION", "app-1") }, "app-1", true));
    }

    [Fact]
    public async Task Application_registration_validation_rejects_invalid_required_fields()
    {
        var repository = new IntegrationApplicationRegistrationRepository();
        var command = new ApplicationRegistrationCommand(repository);

        var ownerId = Guid.NewGuid().ToString();
        var nameResult = await command.ExecuteAsync(new RegisterApplicationRequest("", "PROJECT", null, null, null, ownerId, null), "creator", CancellationToken.None);
        var ownerResult = await command.ExecuteAsync(new RegisterApplicationRequest("Atlas", "PROJECT", null, null, null, "not-a-uuid", null), "creator", CancellationToken.None);
        var urlResult = await command.ExecuteAsync(new RegisterApplicationRequest("Atlas", "PROJECT", null, "ftp://invalid", null, ownerId, null), "creator", CancellationToken.None);

        Assert.Equal("INVALID_NAME", nameResult.ErrorCode);
        Assert.Equal("OWNER_REQUIRED", ownerResult.ErrorCode);
        Assert.Equal("INVALID_URL", urlResult.ErrorCode);
        Assert.False(repository.Registered);
    }

    [Fact]
    public async Task Application_registration_rejects_invalid_lookup_ids()
    {
        var repository = new IntegrationApplicationRegistrationRepository();
        var command = new ApplicationRegistrationCommand(repository);

        var result = await command.ExecuteAsync(new RegisterApplicationRequest(
            "Atlas", "PROJECT", null, null, null, Guid.NewGuid().ToString(), null,
            "not-a-uuid", null, null), Guid.NewGuid().ToString(), CancellationToken.None);

        Assert.Equal("INVALID_LOOKUP_ID", result.ErrorCode);
        Assert.False(repository.Registered);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Application_registration_defaults_blank_owner_to_creator(string? ownerId)
    {
        var repository = new IntegrationApplicationRegistrationRepository();
        var command = new ApplicationRegistrationCommand(repository);
        var creatorId = Guid.NewGuid().ToString();

        var result = await command.ExecuteAsync(new RegisterApplicationRequest("Atlas", "PROJECT", null, null, null, ownerId, null), creatorId, CancellationToken.None);

        Assert.Equal(creatorId, result.Application?.OwnerId);
    }

    [Fact]
    public async Task Application_registration_preserves_explicit_owner()
    {
        var repository = new IntegrationApplicationRegistrationRepository();
        var command = new ApplicationRegistrationCommand(repository);
        var creatorId = Guid.NewGuid().ToString();
        var ownerId = Guid.NewGuid().ToString();

        var result = await command.ExecuteAsync(new RegisterApplicationRequest("Atlas", "PROJECT", null, null, null, ownerId, null), creatorId, CancellationToken.None);

        Assert.Equal(ownerId, result.Application?.OwnerId);
    }

    [Fact]
    public async Task Application_registration_rejects_invalid_creator_when_owner_is_blank()
    {
        var repository = new IntegrationApplicationRegistrationRepository();
        var command = new ApplicationRegistrationCommand(repository);

        var result = await command.ExecuteAsync(new RegisterApplicationRequest("Atlas", "PROJECT", null, null, null, null, null), "not-a-uuid", CancellationToken.None);

        Assert.Equal("OWNER_REQUIRED", result.ErrorCode);
        Assert.False(repository.Registered);
    }

    [Fact]
    public async Task Application_registration_rejects_duplicates()
    {
        var repository = new IntegrationApplicationRegistrationRepository(existingCode: "NEX-PROJECT-00001");
        var command = new ApplicationRegistrationCommand(repository);

        var result = await command.ExecuteAsync(new RegisterApplicationRequest("Atlas", "PROJECT", "Description", "https://atlas.example", null, Guid.NewGuid().ToString(), "DRAFT"), "creator", CancellationToken.None);

        Assert.Equal("DUPLICATE_APPLICATION", result.ErrorCode);
    }

    [Fact]
    public async Task Concurrent_application_registration_calls_use_one_successful_insert()
    {
        var repository = new IntegrationApplicationRegistrationRepository();
        var command = new ApplicationRegistrationCommand(repository);
        var request = new RegisterApplicationRequest("Atlas", "PROJECT", null, null, null, Guid.NewGuid().ToString(), null);

        var results = await Task.WhenAll(
            command.ExecuteAsync(request, "creator", CancellationToken.None),
            command.ExecuteAsync(request, "creator", CancellationToken.None));

        Assert.Equal(1, results.Count(result => result.Application is not null));
        Assert.Equal(1, results.Count(result => result.ErrorCode == "DUPLICATE_APPLICATION"));
    }

    [Fact]
    public async Task Application_registration_endpoint_is_unauthorized_without_apps_admin_policy()
    {
        var attributes = typeof(AppsController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
            .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>();

        Assert.Contains(attributes, attribute => attribute.Policy == "AppsAdminAccess");
    }

    [Fact]
    public async Task Release_registration_requires_semantic_version()
    {
        var repository = new IntegrationApplicationReleaseRepository();
        var command = new ApplicationReleaseCommand(repository);

        var invalid = await command.CreateAsync("app-1", new RegisterReleaseRequest("1.2", null, null, null), "creator", CancellationToken.None);

        Assert.Equal("INVALID_VERSION", invalid.ErrorCode);
        Assert.Equal(0, repository.CreateCalls);
    }

    [Fact]
    public async Task Release_registration_rejects_duplicate_application_version()
    {
        var repository = new IntegrationApplicationReleaseRepository { DuplicateVersion = true };
        var command = new ApplicationReleaseCommand(repository);

        var result = await command.CreateAsync("app-1", new RegisterReleaseRequest("1.0.0", null, null, null), "creator", CancellationToken.None);

        Assert.Equal("RELEASE_ALREADY_EXISTS", result.ErrorCode);
    }

    [Fact]
    public async Task Release_publish_and_rollback_are_not_repeated()
    {
        var repository = new IntegrationApplicationReleaseRepository
        {
            Published = true,
            RolledBack = true
        };
        var command = new ApplicationReleaseCommand(repository);

        var published = await command.PublishAsync("app-1", "release-1", "editor", CancellationToken.None);
        var rolledBack = await command.RollbackAsync("app-1", "release-1", "editor", CancellationToken.None);

        Assert.Equal("RELEASE_ALREADY_PUBLISHED", published.ErrorCode);
        Assert.Equal("RELEASE_ALREADY_ROLLBACKED", rolledBack.ErrorCode);
    }

    [Fact]
    public async Task Application_release_users_are_listed_for_application()
    {
        var repository = new IntegrationApplicationReleaseRepository();
        var command = new ApplicationReleaseCommand(repository);

        var users = await command.ListUsersAsync("app-1", CancellationToken.None);

        Assert.Single(users);
        Assert.Equal("app-1", users.Single().ApplicationId);
    }

    [Fact]
    public async Task Feature_registration_validates_code_name_type_and_status()
    {
        var repository = new IntegrationApplicationFeatureRepository();
        var command = new ApplicationFeatureCommand(repository);

        var invalidCode = await command.CreateFeatureAsync("app-1", new CreateApplicationFeatureRequest("", "Feature", null, null, null, null, null, null, null, null, null, null, null, null, null, null), "actor", CancellationToken.None);
        var invalidName = await command.CreateFeatureAsync("app-1", new CreateApplicationFeatureRequest("FEATURE", "", null, null, null, null, null, null, null, null, null, null, null, null, null, null), "actor", CancellationToken.None);
        var invalidType = await command.CreateFeatureAsync("app-1", new CreateApplicationFeatureRequest("FEATURE", "Feature", null, null, null, "INVALID", null, null, null, null, null, null, null, null, null, null), "actor", CancellationToken.None);
        var invalidStatus = await command.CreateFeatureAsync("app-1", new CreateApplicationFeatureRequest("FEATURE", "Feature", null, null, null, "BOOLEAN", null, null, null, "REMOVED", null, null, null, null, null, null), "actor", CancellationToken.None);

        Assert.Equal("INVALID_FEATURE_CODE", invalidCode.ErrorCode);
        Assert.Equal("INVALID_FEATURE_NAME", invalidName.ErrorCode);
        Assert.Equal("INVALID_FEATURE_TYPE", invalidType.ErrorCode);
        Assert.Equal("INVALID_STATUS", invalidStatus.ErrorCode);
    }

    [Fact]
    public async Task Feature_registration_rejects_duplicate_category_parent_and_parent_cycles()
    {
        var repository = new IntegrationApplicationFeatureRepository
        {
            DuplicateFeature = true,
            InvalidCategory = true,
            InvalidParent = true
        };
        var command = new ApplicationFeatureCommand(repository);

        var duplicate = await command.CreateFeatureAsync("app-1", new CreateApplicationFeatureRequest("FEATURE", "Feature", null, null, null, "BOOLEAN", null, null, null, "ACTIVE", null, null, null, null, null, null), "actor", CancellationToken.None);
        Assert.Equal("FEATURE_ALREADY_EXISTS", duplicate.ErrorCode);

        repository.DuplicateFeature = false;
        var invalidCategory = await command.CreateFeatureAsync("app-1", new CreateApplicationFeatureRequest("FEATURE", "Feature", null, null, "category-1", "BOOLEAN", null, null, null, "ACTIVE", null, null, null, null, null, null), "actor", CancellationToken.None);
        Assert.Equal("CATEGORY_NOT_FOUND", invalidCategory.ErrorCode);

        repository.InvalidCategory = false;
        var invalidParent = await command.CreateFeatureAsync("app-1", new CreateApplicationFeatureRequest("FEATURE", "Feature", null, null, null, "BOOLEAN", "feature-cycle", null, null, "ACTIVE", null, null, null, null, null, null), "actor", CancellationToken.None);
        Assert.Equal("PARENT_FEATURE_NOT_FOUND", invalidParent.ErrorCode);
    }

    [Fact]
    public async Task Feature_category_and_retirement_preserve_status_and_visibility()
    {
        var repository = new IntegrationApplicationFeatureRepository();
        var command = new ApplicationFeatureCommand(repository);

        var category = await command.CreateCategoryAsync("app-1", new FeatureCategoryRequest("core", "Core", null, 1), "actor", CancellationToken.None);
        var retired = await command.RetireFeatureAsync("app-1", "feature-1", "actor", CancellationToken.None);

        Assert.Equal("CORE", category.Category?.CategoryCode);
        Assert.Equal("RETIRED", retired.Feature?.Status);
        Assert.False(retired.Feature?.IsActive);
        Assert.False(retired.Feature?.IsAvailableForSubscription);
    }

    [Fact]
    public async Task Subscription_registration_validates_relationships_and_dates()
    {
        var repository = new IntegrationApplicationSubscriptionRepository();
        var command = new ApplicationSubscriptionCommand(repository);

        var invalidApp = await command.CreateAsync(new CreateApplicationSubscriptionRequest("bad", Guid.NewGuid().ToString(), "package", DateTime.UtcNow, null, 5, "ACTIVE", "MONTHLY", null, "USD", null), "actor", CancellationToken.None);
        var invalidTenant = await command.CreateAsync(new CreateApplicationSubscriptionRequest(Guid.NewGuid().ToString(), "bad", "package", DateTime.UtcNow, null, 5, "ACTIVE", "MONTHLY", null, "USD", null), "actor", CancellationToken.None);
        var invalidPeriod = await command.CreateAsync(new CreateApplicationSubscriptionRequest(Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), "package", DateTime.UtcNow, DateTime.UtcNow.AddDays(-1), 5, "ACTIVE", "MONTHLY", null, "USD", null), "actor", CancellationToken.None);

        Assert.Equal("INVALID_APPLICATION_ID", invalidApp.ErrorCode);
        Assert.Equal("INVALID_TENANT_ID", invalidTenant.ErrorCode);
        Assert.Equal("INVALID_SUBSCRIPTION_PERIOD", invalidPeriod.ErrorCode);
    }

    [Fact]
    public async Task Subscription_and_allocation_reject_duplicates_and_context_mismatches()
    {
        var repository = new IntegrationApplicationSubscriptionRepository
        {
            SubscriptionDuplicate = true,
            AllocationDuplicate = true,
            ContextMismatch = true
        };
        var command = new ApplicationSubscriptionCommand(repository);

        var subscription = await command.CreateAsync(new CreateApplicationSubscriptionRequest(Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), "package", DateTime.UtcNow, null, 5, "ACTIVE", "MONTHLY", null, "USD", null), "actor", CancellationToken.None);
        Assert.Equal("SUBSCRIPTION_ALREADY_EXISTS", subscription.ErrorCode);

        var allocation = await command.CreateAllocationAsync(new CreateApplicationAllocationRequest(Guid.NewGuid().ToString(), "subscription", Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), null, DateTime.UtcNow, null), "actor", CancellationToken.None);
        Assert.Equal("SUBSCRIPTION_CONTEXT_MISMATCH", allocation.ErrorCode);

        repository.ContextMismatch = false;
        var duplicateUser = await command.CreateAllocationAsync(new CreateApplicationAllocationRequest(Guid.NewGuid().ToString(), "subscription", Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), null, DateTime.UtcNow, null), "actor", CancellationToken.None);
        Assert.Equal("USER_ALREADY_ALLOCATED", duplicateUser.ErrorCode);
    }

    [Fact]
    public async Task Allocation_enforces_seat_limit_and_can_be_revoked()
    {
        var repository = new IntegrationApplicationSubscriptionRepository { SeatLimitExceeded = true };
        var command = new ApplicationSubscriptionCommand(repository);

        var allocation = await command.CreateAllocationAsync(new CreateApplicationAllocationRequest(Guid.NewGuid().ToString(), "subscription", Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), null, DateTime.UtcNow, null), "actor", CancellationToken.None);
        Assert.Equal("LICENSED_SEAT_LIMIT_EXCEEDED", allocation.ErrorCode);

        repository.SeatLimitExceeded = false;
        var revoked = await command.RevokeAllocationAsync("allocation-1", "actor", CancellationToken.None);
        Assert.Equal("REVOKED", revoked.Allocation?.AllocationStatus);
    }

    [Fact]
    public async Task Access_request_approval_rejects_resolved_requests_and_seat_overflow()
    {
        var repository = new IntegrationApplicationAccessRepository
        {
            RequestResolved = true,
            SeatLimitExceeded = true
        };
        var command = new ApplicationAccessCommand(repository);

        var resolved = await command.ApproveAsync("request-1", "actor", CancellationToken.None);
        Assert.Equal("ACCESS_REQUEST_RESOLVED", resolved.ErrorCode);

        repository.RequestResolved = false;
        var approval = await command.ApproveAsync("request-1", "actor", CancellationToken.None);
        Assert.Equal("LICENSED_SEAT_LIMIT_EXCEEDED", approval.ErrorCode);
    }

    [Fact]
    public async Task Access_validation_returns_authoritative_application_reasons()
    {
        var repository = new IntegrationApplicationAccessRepository
        {
            AccessReason = "SUBSCRIPTION_EXPIRED"
        };
        var command = new ApplicationAccessCommand(repository);

        var result = await command.ValidateAccessAsync(Guid.NewGuid().ToString(), "NEX-PROJECT", Guid.NewGuid().ToString(), CancellationToken.None);

        Assert.False(result.Allowed);
        Assert.Equal("SUBSCRIPTION_EXPIRED", result.ReasonCode);
    }

    [Fact]
    public async Task Entitlement_validation_is_feature_specific_and_supports_quota_reasons()
    {
        var repository = new IntegrationApplicationAccessRepository
        {
            EntitlementAllowed = false,
            EntitlementReason = "QUOTA_EXCEEDED"
        };
        var command = new ApplicationAccessCommand(repository);

        var result = await command.CheckEntitlementAsync(new EntitlementCheckRequest("NEX-PROJECT", "API_CALLS", Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), true, 1), CancellationToken.None);

        Assert.False(result.Allowed);
        Assert.Equal("API_CALLS", result.FeatureCode);
        Assert.Equal("QUOTA_EXCEEDED", result.ReasonCode);
    }

    [Fact]
    public async Task Public_catalog_query_normalizes_pagination()
    {
        var repository = new IntegrationPublicCatalogRepository();
        var command = new PublicCatalogCommand(repository);

        var result = await command.GetCatalogAsync(new PublicCatalogQuery(null, null, null, "name", 0, 100), CancellationToken.None);

        Assert.Equal(1, result.Page);
        Assert.Equal(24, result.PageSize);
    }

    [Fact]
    public async Task Public_catalog_requires_published_visible_application()
    {
        var repository = new IntegrationPublicCatalogRepository();
        var command = new PublicCatalogCommand(repository);

        var detail = await command.GetApplicationAsync("unpublished", CancellationToken.None);
        var pricing = await command.GetPricingAsync("unpublished", CancellationToken.None);

        Assert.Null(detail);
        Assert.Null(pricing);
    }

    [Fact]
    public async Task Public_catalog_preserves_snapshot_pricing()
    {
        var repository = new IntegrationPublicCatalogRepository
        {
            PublishedDetail = true
        };
        var command = new PublicCatalogCommand(repository);

        var pricing = await command.GetPricingAsync("published", CancellationToken.None);

        Assert.NotNull(pricing);
        Assert.Contains(pricing.Packages, package => package != null);
        Assert.Equal("BASIC", pricing.Tiers.First());
    }

    [Fact]
    public async Task Catalog_service_validates_code_name_price_and_uuid_application()
    {
        var repository = new IntegrationApplicationServiceRepository();
        var command = new ApplicationServiceCommand(repository);

        var invalidCode = await command.CreateServiceAsync(new CatalogServiceRequest(null, "", "Setup", null, null, null, null, 100m, null, null, null, null, null, null, null), CancellationToken.None);
        var invalidName = await command.CreateServiceAsync(new CatalogServiceRequest(null, "SETUP", "", null, null, null, null, 100m, null, null, null, null, null, null, null), CancellationToken.None);
        var invalidPrice = await command.CreateServiceAsync(new CatalogServiceRequest(null, "SETUP", "Setup", null, null, null, null, -1m, null, null, null, null, null, null, null), CancellationToken.None);

        Assert.Equal("INVALID_SERVICE_CODE", invalidCode.ErrorCode);
        Assert.Equal("INVALID_SERVICE_NAME", invalidName.ErrorCode);
        Assert.Equal("INVALID_BASE_PRICE", invalidPrice.ErrorCode);
    }

    [Fact]
    public async Task Package_bundle_validates_item_type_and_required_service()
    {
        var repository = new IntegrationApplicationServiceRepository();
        var command = new ApplicationServiceCommand(repository);

        var invalidType = await command.CreateBundleAsync(new PackageBundleRequest("package", "UNKNOWN", null, null, null, null, null, false, null, null, null, null, null, null, null, null), CancellationToken.None);
        var missingService = await command.CreateBundleAsync(new PackageBundleRequest("package", "SERVICE", null, null, null, null, null, false, null, null, null, null, null, null, null, null), CancellationToken.None);

        Assert.Equal("INVALID_ITEM_TYPE", invalidType.ErrorCode);
        Assert.Equal("SERVICE_REQUIRED", missingService.ErrorCode);
    }

    [Fact]
    public async Task Service_order_and_fulfillment_preserve_uuid_and_historical_item_identity()
    {
        var repository = new IntegrationApplicationServiceRepository();
        var command = new ApplicationServiceCommand(repository);

        var order = await command.CreateOrderAsync(new CreateServiceOrderRequest("subscription", Guid.NewGuid().ToString(), Guid.NewGuid(), Guid.NewGuid().ToString(), 2, 25m, "USD", "PENDING"), "actor", CancellationToken.None);
        Assert.True(order.Order is not null);
        Assert.NotEqual(Guid.Empty, order.Order!.Id);

        var fulfillment = await command.AddFulfillmentAsync(order.Order.Id, "COMPLETED", "Finished", "actor", CancellationToken.None);
        Assert.Equal("COMPLETED", fulfillment.Fulfillment?.Status);

        var items = await command.ListSubscriptionItemsAsync("subscription", CancellationToken.None);
        Assert.Single(items);
        Assert.Equal("SERVICE", items.Single().ItemType);
    }

    [Fact]
    public async Task Service_order_rejects_invalid_quantity_status_and_tenant()
    {
        var repository = new IntegrationApplicationServiceRepository();
        var command = new ApplicationServiceCommand(repository);

        var quantity = await command.CreateOrderAsync(new CreateServiceOrderRequest(null, Guid.NewGuid().ToString(), Guid.NewGuid(), Guid.NewGuid().ToString(), 0, null, null, null), "actor", CancellationToken.None);
        var status = await command.CreateOrderAsync(new CreateServiceOrderRequest(null, Guid.NewGuid().ToString(), Guid.NewGuid(), Guid.NewGuid().ToString(), 1, null, null, "UNKNOWN"), "actor", CancellationToken.None);

        Assert.Equal("INVALID_QUANTITY", quantity.ErrorCode);
        Assert.Equal("INVALID_STATUS", status.ErrorCode);
    }

    [Fact]
    public void Jwt_validation_rejects_expired_apps_admin_token()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("test-signing-key-at-least-32-characters"));
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([
                new Claim(JwtRegisteredClaimNames.Sub, "user-id"),
                new Claim("authVersion", "3"),
                new Claim("roles", "NEXA_APPS_ADMIN")
            ]),
            Issuer = "nexaware-identity",
            Audience = "nexaware-apps",
            NotBefore = DateTime.UtcNow.AddMinutes(-10),
            Expires = DateTime.UtcNow.AddMinutes(-1),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };
        var encoded = new JwtSecurityTokenHandler().CreateEncodedJwt(descriptor);
        var parameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = key,
            ValidateIssuer = true,
            ValidIssuer = "nexaware-identity",
            ValidateAudience = true,
            ValidAudience = "nexaware-apps",
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };

        Assert.Throws<SecurityTokenExpiredException>(() =>
            new JwtSecurityTokenHandler().ValidateToken(encoded, parameters, out _));
    }

    [Fact]
    public async Task Approved_environment_contexts_can_connect_when_configured()
    {
        var authUrl = Environment.GetEnvironmentVariable("NEXA_AUTH_DATABASE_URL");
        var appsUrl = Environment.GetEnvironmentVariable("NEXA_APPS_DATABASE_URL");

        if (string.IsNullOrWhiteSpace(authUrl) && string.IsNullOrWhiteSpace(appsUrl))
            return;

        var configuration = new ConfigurationManager();
        configuration["Database:Auth:ConnectionString"] = authUrl;
        configuration["Database:Apps:ConnectionString"] = appsUrl;

        var authConnection = DependencyInjection.ResolveConnectionString(configuration, "Database:Auth:ConnectionString", "NEXA_AUTH_DATABASE_URL", "nexa_auth");
        var appsConnection = DependencyInjection.ResolveConnectionString(configuration, "Database:Apps:ConnectionString", "NEXA_APPS_DATABASE_URL", "nexa_app_manager");

        if (!string.IsNullOrWhiteSpace(authConnection))
        {
            using var auth = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseNpgsql(authConnection).Options);
            Assert.True(await auth.Database.CanConnectAsync());
        }

        if (!string.IsNullOrWhiteSpace(appsConnection))
        {
            using var apps = new AppsDbContext(new DbContextOptionsBuilder<AppsDbContext>().UseNpgsql(appsConnection).Options);
            Assert.True(await apps.Database.CanConnectAsync());
        }
    }
}

internal sealed class IntegrationAccountRepository : IAccountRepository
{
    public Task<AuthProfileDto?> GetProfileAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult<AuthProfileDto?>(new AuthProfileDto(userId, "NEX-TEST1234567890", "alex@example.test", "Alex", "Morgan", "Alex Morgan", null, "ACTIVE", null, null, Array.Empty<ExternalIdentityDto>(), Array.Empty<RoleAssignmentDto>(), Array.Empty<string>()));
    public Task<bool> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<bool> ChangePasswordAsync(string userId, string currentPasswordHash, string newPasswordHash, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<bool> RequestEmailChangeAsync(string userId, string newEmail, string verificationTokenHash, DateTime expiresAt, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<PagedUserSearchResultDto> SearchUsersAsync(UserSearchRequest request, CancellationToken cancellationToken = default) => Task.FromResult(new PagedUserSearchResultDto(Array.Empty<UserSearchResultDto>(), request.Page, request.PageSize, 0));
    public Task<bool> SetUserStatusAsync(string actorId, string userId, string status, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<string?> GetPasswordHashAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult<string?>("$2b$12$integration-placeholder");
    public Task<AdminCreateUserResponse?> CreateUserAsync(string actorId, AdminCreateUserRequest request, string passwordHash, string initialPassword, CancellationToken cancellationToken = default)
        => Task.FromResult<AdminCreateUserResponse?>(new AdminCreateUserResponse(Guid.NewGuid().ToString(), "NEX-TEST1234567890", request.Email, "ACTIVE", initialPassword));
    public Task<bool> EditUserAsync(string actorId, string userId, AdminEditUserRequest request, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<bool> AdminResetPasswordAsync(string actorId, string userId, string passwordHash, CancellationToken cancellationToken = default) => Task.FromResult(true);
}

internal sealed class IntegrationApplicationServiceRepository : IApplicationServiceRepository
{
    public Task<IReadOnlyCollection<CatalogServiceDto>> ListServicesAsync(string? applicationId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<CatalogServiceDto>>(Array.Empty<CatalogServiceDto>());

    public Task<ServiceOperationResult> CreateServiceAsync(CatalogServiceRequest request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var service = new CatalogServiceDto(Guid.NewGuid(), request.ApplicationId, request.ServiceCode.Trim().ToUpperInvariant(),
            request.ServiceName.Trim(), request.Description, request.Category ?? "TECHNICAL_SUPPORT",
            request.DeliveryMode ?? "REMOTE", request.PricingModel ?? "ONE_TIME", request.BasePrice,
            request.Currency ?? "USD", request.BillingUnit ?? "ONE_TIME", request.EstimatedDuration,
            request.Availability ?? "ANY", request.Status ?? "DRAFT", request.IsPubliclyVisible ?? true,
            request.DisplayOrder ?? 0, now, now);
        return Task.FromResult(new ServiceOperationResult(service, null, null));
    }

    public Task<ServiceOperationResult> CreateBundleAsync(PackageBundleRequest request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var bundle = new PackageBundleDto(Guid.NewGuid(), request.PackageId, request.ItemType,
            request.FeatureId, request.BundledApplicationId, request.ServiceId, request.ParentItemId,
            request.InclusionMode, request.IsOptional, request.MonthlyPriceOverride, request.AnnualPriceOverride,
            request.OneTimePriceOverride, request.LimitValue, request.LimitUnit, request.DisplayValue,
            request.UserLimit, request.DisplayOrder ?? 1, now, now);
        return Task.FromResult(new ServiceOperationResult(null, bundle, null));
    }

    public Task<IReadOnlyCollection<PackageBundleDto>> ListBundlesAsync(string packageId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<PackageBundleDto>>(Array.Empty<PackageBundleDto>());

    public Task<IReadOnlyCollection<ServiceOrderDto>> ListOrdersAsync(string? tenantId, string? subscriptionId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<ServiceOrderDto>>(Array.Empty<ServiceOrderDto>());

    public Task<ServiceOrderOperationResult> CreateOrderAsync(CreateServiceOrderRequest request, string actorId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var orderId = Guid.NewGuid();
        var unitPrice = request.UnitPrice ?? 25m;
        var order = new ServiceOrderDto(orderId, request.SubscriptionId, request.TenantId, request.ServiceId,
            request.OrderedByUserId, "Setup", "ONE_TIME", false, request.Quantity,
            unitPrice, unitPrice * request.Quantity, request.Currency ?? "USD",
            request.Status ?? "PENDING", "NOT_STARTED", now, now);
        return Task.FromResult(new ServiceOrderOperationResult(order, null, null));
    }

    public Task<ServiceOrderOperationResult> AddFulfillmentAsync(Guid orderId, string status, string? notes, string actorId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var fulfillment = new ServiceFulfillmentDto(Guid.NewGuid(), orderId, status, notes, actorId, now);
        var order = new ServiceOrderDto(orderId, null, Guid.NewGuid().ToString(), Guid.NewGuid(), actorId,
            "Setup", "ONE_TIME", false, 1, 25m, 25m, "USD", "PENDING", status, now, now);
        return Task.FromResult(new ServiceOrderOperationResult(order, fulfillment, null));
    }

    public Task<IReadOnlyCollection<SubscriptionItemDto>> ListSubscriptionItemsAsync(string subscriptionId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        IReadOnlyCollection<SubscriptionItemDto> items = new[]
        {
            new SubscriptionItemDto(Guid.NewGuid(), subscriptionId, "SERVICE", Guid.NewGuid().ToString(), null,
                "Setup", "ADDON", true, 1, 25m, 0m, 25m, "ONE_TIME", "ACTIVE", null, now)
        };
        return Task.FromResult(items);
    }
}

internal sealed class IntegrationPublicCatalogRepository : IPublicCatalogRepository
{
    public bool PublishedDetail { get; set; }

    public Task<PublicCatalogResult> GetCatalogAsync(PublicCatalogQuery query, CancellationToken cancellationToken)
        => Task.FromResult(new PublicCatalogResult(Array.Empty<PublicCatalogProduct>(), Array.Empty<string>(), Array.Empty<string>(), query.Page, query.PageSize, 0, 0));

    public Task<PublicApplicationDetail?> GetApplicationAsync(string applicationId, CancellationToken cancellationToken)
        => Task.FromResult(PublishedDetail && applicationId == "published"
            ? new PublicApplicationDetail(applicationId, "NEX-PROJECT-00001", "Published App", null, "Description", null, "CORE", "PROJECT", "1.0.0", DateTime.UtcNow, null, Array.Empty<object>(), Array.Empty<object>(), true, true, Array.Empty<object>(), Array.Empty<object>(), Array.Empty<object>())
            : null);

    public Task<PublicPricingResult?> GetPricingAsync(string applicationId, CancellationToken cancellationToken)
    {
        if (!PublishedDetail || applicationId != "published")
            return Task.FromResult<PublicPricingResult?>(null);

        var package = new { id = "package-1", name = "Basic", tier = "BASIC", monthlyPrice = 10m, currency = "USD" };
        return Task.FromResult<PublicPricingResult?>(new PublicPricingResult(
            new { Id = applicationId, Code = "NEX-PROJECT-00001", Name = "Published App" },
            new { Version = 1, PublishedAt = DateTime.UtcNow },
            new[] { "BASIC", "ADVANCED", "PREMIUM", "ENTERPRISE", "CUSTOM" },
            new object[] { package },
            Array.Empty<object>()));
    }

    public Task<PublicPackageMatrixResult?> GetPackageMatrixAsync(string applicationId, CancellationToken cancellationToken)
        => Task.FromResult(PublishedDetail
            ? new PublicPackageMatrixResult(applicationId, "Published App", 1, DateTime.UtcNow,
                new[] { "BASIC", "ADVANCED", "PREMIUM", "ENTERPRISE", "CUSTOM" },
                Array.Empty<object>(), Array.Empty<object>())
            : null);

    public Task<IReadOnlyCollection<HelpRegistryProjectDto>> GetHelpRegistryAsync(bool includeArchived, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<HelpRegistryProjectDto>>(Array.Empty<HelpRegistryProjectDto>());
}

internal sealed class IntegrationApplicationAccessRepository : IApplicationAccessRepository
{
    public bool RequestResolved { get; set; }
    public bool SeatLimitExceeded { get; set; }
    public string? AccessReason { get; set; }
    public bool EntitlementAllowed { get; set; } = true;
    public string? EntitlementReason { get; set; }

    public Task<IReadOnlyCollection<ApplicationAccessRequestDto>> ListAsync(string? status, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<ApplicationAccessRequestDto>>(Array.Empty<ApplicationAccessRequestDto>());

    public Task<AccessRequestOperationResult> ApproveAsync(string requestId, string operatorId, CancellationToken cancellationToken)
    {
        if (RequestResolved) return Task.FromResult(new AccessRequestOperationResult(null, "ACCESS_REQUEST_RESOLVED"));
        if (SeatLimitExceeded) return Task.FromResult(new AccessRequestOperationResult(null, "LICENSED_SEAT_LIMIT_EXCEEDED"));
        var now = DateTime.UtcNow;
        return Task.FromResult(new AccessRequestOperationResult(new ApplicationAccessRequestDto(requestId,
            Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), null,
            now, null, "APPROVED", now, operatorId, now, null), null));
    }

    public Task<AccessRequestOperationResult> RejectAsync(string requestId, string operatorId, string? reviewNotes, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        return Task.FromResult(new AccessRequestOperationResult(new ApplicationAccessRequestDto(requestId,
            Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), null,
            now, null, "REJECTED", now, operatorId, now, reviewNotes), null));
    }

    public Task<AccessValidationResult> ValidateAccessAsync(string userId, string applicationCode, string tenantId, CancellationToken cancellationToken)
        => Task.FromResult(new AccessValidationResult(false, AccessReason, "Validation denied.", applicationCode, null, Array.Empty<string>(), null));

    public Task<EntitlementCheckResult> CheckEntitlementAsync(EntitlementCheckRequest request, CancellationToken cancellationToken)
        => Task.FromResult(new EntitlementCheckResult(EntitlementAllowed, request.FeatureCode, "Feature", "BOOLEAN",
            EntitlementAllowed ? null : 10m, EntitlementAllowed ? 0 : 10, EntitlementAllowed ? null : 0m,
            "COUNT", null, EntitlementReason, EntitlementReason is null ? null : "Usage quota exceeded."));
}

internal sealed class IntegrationApplicationSubscriptionRepository : IApplicationSubscriptionRepository
{
    public bool SubscriptionDuplicate { get; set; }
    public bool AllocationDuplicate { get; set; }
    public bool ContextMismatch { get; set; }
    public bool SeatLimitExceeded { get; set; }

    public Task<IReadOnlyCollection<ApplicationSubscriptionDto>> ListAsync(string? applicationId, string? tenantId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<ApplicationSubscriptionDto>>(Array.Empty<ApplicationSubscriptionDto>());

    public Task<SubscriptionOperationResult> CreateAsync(CreateApplicationSubscriptionRequest request, string actorId, CancellationToken cancellationToken)
        => Task.FromResult(new SubscriptionOperationResult(null,
            SubscriptionDuplicate ? "SUBSCRIPTION_ALREADY_EXISTS" : null));

    public Task<IReadOnlyCollection<ApplicationAllocationDto>> ListAllocationsAsync(string applicationId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<ApplicationAllocationDto>>(Array.Empty<ApplicationAllocationDto>());

    public Task<AllocationOperationResult> CreateAllocationAsync(CreateApplicationAllocationRequest request, string actorId, CancellationToken cancellationToken)
    {
        if (ContextMismatch) return Task.FromResult(new AllocationOperationResult(null, "SUBSCRIPTION_CONTEXT_MISMATCH"));
        if (SeatLimitExceeded) return Task.FromResult(new AllocationOperationResult(null, "LICENSED_SEAT_LIMIT_EXCEEDED"));
        if (AllocationDuplicate) return Task.FromResult(new AllocationOperationResult(null, "USER_ALREADY_ALLOCATED"));

        var now = DateTime.UtcNow;
        return Task.FromResult(new AllocationOperationResult(new ApplicationAllocationDto(
            Guid.NewGuid().ToString(), request.ApplicationId, request.SubscriptionId,
            request.TenantId, request.UserId, request.RoleId, request.AllocationStart,
            request.AllocationEnd, "APPROVED", "ACTIVE", actorId, now, actorId, now,
            null, null, null, now, now), null));
    }

    public Task<AllocationOperationResult> RevokeAllocationAsync(string allocationId, string actorId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        return Task.FromResult(new AllocationOperationResult(new ApplicationAllocationDto(
            allocationId, Guid.NewGuid().ToString(), Guid.NewGuid().ToString(),
            Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), null, now, null,
            "APPROVED", "REVOKED", actorId, now, actorId, now,
            actorId, now, null, now, now), null));
    }
}

internal sealed class IntegrationApplicationFeatureRepository : IApplicationFeatureRepository
{
    public bool DuplicateFeature { get; set; }
    public bool InvalidCategory { get; set; }
    public bool InvalidParent { get; set; }

    public Task<IReadOnlyCollection<ApplicationFeatureDto>> ListFeaturesAsync(string applicationId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<ApplicationFeatureDto>>(Array.Empty<ApplicationFeatureDto>());

    public Task<IReadOnlyCollection<FeatureCategoryDto>> ListCategoriesAsync(string applicationId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<FeatureCategoryDto>>(Array.Empty<FeatureCategoryDto>());

    public Task<IReadOnlyCollection<FeatureSuggestionDto>> ListSuggestionsByTypeAsync(string featureType, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<FeatureSuggestionDto>>(Array.Empty<FeatureSuggestionDto>());

    public Task<ApplicationFeatureDto?> GetFeatureAsync(string applicationId, string featureId, CancellationToken cancellationToken)
        => Task.FromResult<ApplicationFeatureDto?>(null);

    public Task<FeatureOperationResult> CreateCategoryAsync(string applicationId, FeatureCategoryRequest request, string actorId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var category = new FeatureCategoryDto(Guid.NewGuid().ToString(), applicationId,
            request.CategoryCode.Trim().ToUpperInvariant(), request.CategoryName.Trim(),
            request.Description?.Trim(), request.DisplayOrder, now, now);
        return Task.FromResult(new FeatureOperationResult(null, category, null));
    }

    public Task<FeatureOperationResult> CreateFeatureAsync(string applicationId, CreateApplicationFeatureRequest request, string actorId, CancellationToken cancellationToken)
    {
        if (DuplicateFeature) return Task.FromResult(new FeatureOperationResult(null, null, "FEATURE_ALREADY_EXISTS"));
        if (InvalidCategory) return Task.FromResult(new FeatureOperationResult(null, null, "CATEGORY_NOT_FOUND"));
        if (InvalidParent) return Task.FromResult(new FeatureOperationResult(null, null, "PARENT_FEATURE_NOT_FOUND"));

        var now = DateTime.UtcNow;
        var feature = new ApplicationFeatureDto(Guid.NewGuid().ToString(), applicationId,
            (request.FeatureCode ?? FeatureCodeGenerator.GenerateNextCode(request.FeatureType, Array.Empty<string>())).Trim().ToUpperInvariant(), request.FeatureName.Trim(), request.Description,
            request.Category ?? "CORE", request.CategoryId, request.FeatureType ?? "BOOLEAN",
            request.DisplayOrder ?? 1, request.Icon, request.IsPubliclyVisible ?? true,
            request.IsAvailableForSubscription ?? true, request.IsIndependentlySellable ?? false,
            request.IsOptionalAddon ?? false, request.DefaultUnit, request.Status == "ACTIVE",
            request.ParentFeatureId, null, "INCLUDED", request.Status ?? "ACTIVE",
            actorId, actorId, now, now);
        return Task.FromResult(new FeatureOperationResult(feature, null, null));
    }

    public Task<FeatureOperationResult> UpdateFeatureAsync(string applicationId, string featureId, UpdateApplicationFeatureRequest request, string actorId, CancellationToken cancellationToken)
        => Task.FromResult(new FeatureOperationResult(null, null, "FEATURE_NOT_FOUND"));

    public Task<FeatureOperationResult> RetireFeatureAsync(string applicationId, string featureId, string actorId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var feature = new ApplicationFeatureDto(featureId, applicationId, "FEATURE", "Feature", null,
            "CORE", null, "BOOLEAN", 1, null, true, false, false, false,
            null, false, null, null, "INCLUDED", "RETIRED", actorId, actorId, now, now);
        return Task.FromResult(new FeatureOperationResult(feature, null, null));
    }
}

internal sealed class IntegrationApplicationReleaseRepository : IApplicationReleaseRepository
{
    public bool DuplicateVersion { get; set; }
    public bool Published { get; set; }
    public bool RolledBack { get; set; }
    public int CreateCalls { get; private set; }

    public Task<IReadOnlyCollection<ApplicationReleaseDto>> ListAsync(string applicationId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<ApplicationReleaseDto>>(Array.Empty<ApplicationReleaseDto>());

    public Task<ApplicationReleaseDto?> GetAsync(string applicationId, string releaseId, CancellationToken cancellationToken)
        => Task.FromResult<ApplicationReleaseDto?>(null);

    public Task<ReleaseOperationResult> CreateAsync(string applicationId, RegisterReleaseRequest request, string creatorId, CancellationToken cancellationToken)
    {
        CreateCalls++;
        if (DuplicateVersion)
            return Task.FromResult(new ReleaseOperationResult(null, "RELEASE_ALREADY_EXISTS"));

        var now = DateTime.UtcNow;
        return Task.FromResult(new ReleaseOperationResult(new ApplicationReleaseDto(
            Guid.NewGuid().ToString(), applicationId, request.Version, request.PlannedReleaseDate,
            null, "PLANNED", request.Description, request.ReleaseNotes, creatorId, now, now,
            "PRODUCTION", false), null));
    }

    public Task<ReleaseOperationResult> UpdateAsync(string applicationId, string releaseId, UpdateReleaseRequest request, CancellationToken cancellationToken)
        => Task.FromResult(new ReleaseOperationResult(null, "RELEASE_NOT_FOUND"));

    public Task<ReleaseOperationResult> PublishAsync(string applicationId, string releaseId, string editorId, CancellationToken cancellationToken)
        => Task.FromResult(new ReleaseOperationResult(null,
            Published ? "RELEASE_ALREADY_PUBLISHED" : null));

    public Task<ReleaseOperationResult> RollbackAsync(string applicationId, string releaseId, string editorId, CancellationToken cancellationToken)
        => Task.FromResult(new ReleaseOperationResult(null,
            RolledBack ? "RELEASE_ALREADY_ROLLBACKED" : null));

    public Task<IReadOnlyCollection<ApplicationUserDto>> ListUsersAsync(string applicationId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        IReadOnlyCollection<ApplicationUserDto> users = new[]
        {
            new ApplicationUserDto(Guid.NewGuid().ToString(), applicationId, Guid.NewGuid().ToString(), "creator", now, now)
        };
        return Task.FromResult(users);
    }
}

internal sealed class IntegrationApplicationRegistrationRepository : IApplicationRegistrationRepository
{
    private readonly object gate = new();
    private readonly string? existingCode;

    public bool Registered { get; private set; }

    public IntegrationApplicationRegistrationRepository(string? existingCode = null)
    {
        this.existingCode = existingCode;
    }

    public Task<ApplicationRegistrationResult> RegisterAsync(
        RegisterApplicationRequest request,
        string creatorId,
        CancellationToken cancellationToken)
    {
        lock (gate)
        {
            if (existingCode is not null || Registered)
            {
                return Task.FromResult(new ApplicationRegistrationResult(null, "DUPLICATE_APPLICATION"));
            }

            Registered = true;
            var now = DateTime.UtcNow;
            var application = new RegisteredApplicationDto(
                Guid.NewGuid().ToString(),
                "NEX-PROJECT-00001",
                request.Name.Trim(),
                request.Description?.Trim(),
                request.Url?.Trim(),
                request.Logo?.Trim(),
                string.IsNullOrWhiteSpace(request.Status) ? "DRAFT" : request.Status.Trim().ToUpperInvariant(),
                Guid.NewGuid().ToString(),
                request.OwnerId!,
                request.Type ?? "PROJECT",
                creatorId,
                creatorId,
                now,
                now);

            return Task.FromResult(new ApplicationRegistrationResult(application, null));
        }
    }
}

internal sealed class IntegrationAuditService : IAuditService
{
    public Task WriteAsync(AuditWriteRequest request, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<IReadOnlyCollection<AuditEntryDto>> SearchAsync(AuditSearchRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyCollection<AuditEntryDto>>(Array.Empty<AuditEntryDto>());
}

internal sealed class IntegrationRbacRepository : IRbacRepository
{
    public Task<IReadOnlyCollection<RoleDto>> ListRolesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyCollection<RoleDto>>(Array.Empty<RoleDto>());
    public Task<IReadOnlyCollection<RoleAssignmentDto>> ListAssignmentsAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyCollection<RoleAssignmentDto>>(Array.Empty<RoleAssignmentDto>());
    public Task<EffectivePermissionsDto> GetEffectivePermissionsAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult(new EffectivePermissionsDto(false, Array.Empty<string>(), Array.Empty<RoleAssignmentDto>()));
    public Task<RoleAssignmentDto?> AssignRoleAsync(string actorId, string userId, AssignRoleRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<RoleAssignmentDto?>(null);
    public Task<bool> RevokeRoleAsync(string actorId, string userId, Guid assignmentId, string? reason, CancellationToken cancellationToken = default)
        => Task.FromResult(true);
    public Task<bool> AssignPermissionToRoleAsync(string actorId, string roleId, string permissionId, CancellationToken cancellationToken = default)
        => Task.FromResult(true);
    public Task<bool> RevokePermissionFromRoleAsync(string actorId, string roleId, string permissionId, CancellationToken cancellationToken = default)
        => Task.FromResult(true);
}

internal sealed class IntegrationPasswordHasher : IPasswordHasher
{
    public string HashPassword(string password, int workFactor = 10) => workFactor == 12
        ? "$2b$12$integration-compatible-placeholder"
        : "$2b$10$integration-compatible-placeholder";
}

internal sealed class IntegrationTokenService : ITokenService
{
    public Task<IssuedTokens?> IssueAsync(string userId, string applicationCode, CancellationToken cancellationToken = default)
        => Task.FromResult<IssuedTokens?>(new IssuedTokens("header.payload.signature", Guid.NewGuid().ToString(), "refresh-proof"));

    public Task<IssuedTokens?> RefreshAsync(string refreshTokenId, string refreshToken, CancellationToken cancellationToken = default)
        => Task.FromResult<IssuedTokens?>(new IssuedTokens("header.payload.signature", Guid.NewGuid().ToString(), "refresh-proof"));

    public Task<bool> RevokeAsync(string refreshTokenId, string? userId, string? refreshToken, CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    public Task RevokeUserFamilyAsync(string userId, string applicationId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

internal sealed class IntegrationExternalIdentityRepository : IExternalIdentityRepository
{
    public Task<ExternalLoginResponse?> AuthenticateAsync(ExternalLoginRequest request, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<ExternalLoginResponse?>(new ExternalLoginResponse(
            Guid.NewGuid().ToString(),
            "NEX-TEST1234567890",
            request.Email!,
            "PENDING",
            0,
            true,
            null,
            null,
            null));
    }
}

internal sealed class IntegrationEmailSender : IEmailSender
{
    public Task SendAsync(string to, string subject, string textBody, string htmlBody, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

internal sealed class IntegrationVerificationRepository : IVerificationRepository
{
    public Task<bool> UserExistsAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<bool> CreatePasswordResetTokenAsync(string email, string tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<string?> ConsumePasswordResetAsync(string email, string tokenHash, string newPasswordHash, CancellationToken cancellationToken = default) => Task.FromResult<string?>(Guid.NewGuid().ToString());
    public Task<bool> VerifyEmailAsync(string email, string tokenHash, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<bool> CreateEmailVerificationTokenAsync(string email, string tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default) => Task.FromResult(true);
}

internal sealed class IntegrationPasswordVerifier : IPasswordVerifier
{
    private readonly bool valid;

    public IntegrationPasswordVerifier(bool valid)
    {
        this.valid = valid;
    }

    public bool Verify(string password, string passwordHash) => valid;
}

internal sealed class IntegrationLoginRepository : ILoginRepository
{
    public string? RequestedEmail { get; private set; }
    public bool LastLoginUpdated { get; private set; }

    public Task<LoginRecord?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        RequestedEmail = email;
        return Task.FromResult<LoginRecord?>(new LoginRecord(
            Guid.NewGuid().ToString(),
            "NEX-TEST1234567890",
            email,
            "Alex Morgan",
            "$2b$10$integration-placeholder",
            "ACTIVE",
            3));
    }

    public Task UpdateLastLoginAsync(string userId, DateTime lastLoginAt, CancellationToken cancellationToken = default)
    {
        LastLoginUpdated = true;
        return Task.CompletedTask;
    }

    public Task RecordLoginAuditAsync(string? userId, string action, DateTime occurredAt, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

internal sealed class IntegrationRegistrationRepository : IRegistrationRepository
{
    public string? RegisteredEmail { get; private set; }

    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task<RegisterUserResponse?> RegisterAsync(RegisterUserRequest request, string normalizedEmail, string passwordHash, string userNumber, CancellationToken cancellationToken = default)
    {
        RegisteredEmail = normalizedEmail;
        return Task.FromResult<RegisterUserResponse?>(new RegisterUserResponse(Guid.NewGuid().ToString(), userNumber, normalizedEmail, "ACTIVE", false));
    }
}
