using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NexaService.Api.Controllers;
using NexaService.Application.Features.Apps;

namespace NexaService.IntegrationTests;

public sealed class HelpAccessTests
{
    [Fact]
    public async Task Inactive_or_missing_user_is_denied_help_registry_and_project_authorization()
    {
        var authRepo = new FakeHelpAccessAuthRepository(new HelpAuthContextDto(
            false, false, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>()));
        var appsRepo = new FakeHelpAccessAppsRepository();
        var command = new HelpAccessCommand(authRepo, appsRepo);

        var registry = await command.GetAuthorizedRegistryAsync("user-inactive", Array.Empty<string>(), true, CancellationToken.None);
        var authz = await command.AuthorizeProjectAsync("user-inactive", Array.Empty<string>(), "APP-CRM", CancellationToken.None);

        Assert.Null(registry);
        Assert.False(authz.IsAuthorized);
        Assert.Equal("UNAUTHORIZED", authz.ErrorCode);
    }

    [Fact]
    public async Task Application_user_can_access_only_corresponding_application_help()
    {
        var authRepo = new FakeHelpAccessAuthRepository(new HelpAuthContextDto(
            true,
            false,
            new[] { "tenant-1" },
            Array.Empty<string>(),
            new[] { "NEX-IDENTITY" }));

        var appsRepo = new FakeHelpAccessAppsRepository(
            authorizedProjects: new[]
            {
                new HelpRegistryProjectDto("APP-CRM", "Nexa CRM", "CRM app", "ACTIVE", false, null, DateTime.UtcNow)
            },
            accessibleCodes: new[] { "APP-CRM" });

        var command = new HelpAccessCommand(authRepo, appsRepo);

        var registry = await command.GetAuthorizedRegistryAsync("user-crm", new[] { "USER" }, false, CancellationToken.None);
        Assert.NotNull(registry);
        Assert.Contains("APP-CRM", registry.AuthorizedProjectCodes, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("nexa-auth", registry.AuthorizedProjectCodes, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("APP-ERP", registry.AuthorizedProjectCodes, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("nexa-manager", registry.AuthorizedProjectCodes, StringComparer.OrdinalIgnoreCase);

        var allowed = await command.AuthorizeProjectAsync("user-crm", new[] { "USER" }, "APP-CRM", CancellationToken.None);
        Assert.True(allowed.IsAuthorized);

        var deniedOtherApp = await command.AuthorizeProjectAsync("user-crm", new[] { "USER" }, "APP-ERP", CancellationToken.None);
        Assert.False(deniedOtherApp.IsAuthorized);
        Assert.Equal("HELP_ACCESS_DENIED", deniedOtherApp.ErrorCode);

        var deniedManager = await command.AuthorizeProjectAsync("user-crm", new[] { "USER" }, "nexa-manager", CancellationToken.None);
        Assert.False(deniedManager.IsAuthorized);
        Assert.Equal("HELP_ACCESS_DENIED", deniedManager.ErrorCode);
    }

    [Fact]
    public async Task Platform_admin_is_authorized_for_all_applications_and_archived_when_requested()
    {
        var authRepo = new FakeHelpAccessAuthRepository(new HelpAuthContextDto(
            true,
            true,
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>()));

        var appsRepo = new FakeHelpAccessAppsRepository(
            authorizedProjects: new[]
            {
                new HelpRegistryProjectDto("APP-CRM", "Nexa CRM", "CRM", "ACTIVE", false, null, DateTime.UtcNow),
                new HelpRegistryProjectDto("APP-OLD", "Old App", "Archived", "ARCHIVED", true, null, DateTime.UtcNow)
            },
            accessibleCodes: new[] { "APP-CRM", "APP-OLD" });

        var command = new HelpAccessCommand(authRepo, appsRepo);

        var withoutArchived = await command.GetAuthorizedRegistryAsync("admin-1", new[] { "PLATFORM_SUPER_ADMIN" }, false, CancellationToken.None);
        Assert.NotNull(withoutArchived);
        Assert.True(withoutArchived.IsPlatformAdmin);
        Assert.Contains("nexa-manager", withoutArchived.AuthorizedProjectCodes);
        Assert.Contains("nexa-auth", withoutArchived.AuthorizedProjectCodes);
        Assert.DoesNotContain("nexa-legacy-portal", withoutArchived.AuthorizedProjectCodes);

        var withArchived = await command.GetAuthorizedRegistryAsync("admin-1", new[] { "PLATFORM_SUPER_ADMIN" }, true, CancellationToken.None);
        Assert.NotNull(withArchived);
        Assert.Contains("nexa-legacy-portal", withArchived.AuthorizedProjectCodes);

        var anyProject = await command.AuthorizeProjectAsync("admin-1", new[] { "PLATFORM_SUPER_ADMIN" }, "APP-ERP", CancellationToken.None);
        Assert.True(anyProject.IsAuthorized);
    }

    [Fact]
    public async Task HelpController_enforces_401_and_403_for_unauthorized_projects()
    {
        var authRepo = new FakeHelpAccessAuthRepository(new HelpAuthContextDto(
            true,
            false,
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>()));
        var appsRepo = new FakeHelpAccessAppsRepository(
            authorizedProjects: new[]
            {
                new HelpRegistryProjectDto("APP-CRM", "Nexa CRM", "CRM", "ACTIVE", false, null, DateTime.UtcNow)
            },
            accessibleCodes: new[] { "APP-CRM" });

        var controller = new HelpController(new HelpAccessCommand(authRepo, appsRepo));

        // Missing subject claim -> 401
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        var unauthResult = await controller.GetAuthorizedRegistry(false, CancellationToken.None);
        Assert.IsType<UnauthorizedObjectResult>(unauthResult);

        // Authenticated CRM user -> 200 for APP-CRM, 403 for APP-ERP
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", "user-crm") }, "TestAuth"));
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };

        var okResult = await controller.AuthorizeProject("APP-CRM", CancellationToken.None);
        Assert.IsType<OkObjectResult>(okResult);

        var forbiddenResult = await controller.AuthorizeProject("APP-ERP", CancellationToken.None);
        var objectResult = Assert.IsType<ObjectResult>(forbiddenResult);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    private sealed class FakeHelpAccessAuthRepository : IHelpAccessAuthRepository
    {
        private readonly HelpAuthContextDto context;

        public FakeHelpAccessAuthRepository(HelpAuthContextDto context)
        {
            this.context = context;
        }

        public Task<HelpAuthContextDto> GetUserHelpAuthContextAsync(
            string userId,
            IReadOnlyCollection<string> jwtRoles,
            CancellationToken cancellationToken)
            => Task.FromResult(context);
    }

    private sealed class FakeHelpAccessAppsRepository : IHelpAccessAppsRepository
    {
        private readonly IReadOnlyCollection<HelpRegistryProjectDto> authorizedProjects;
        private readonly HashSet<string> accessibleCodes;

        public FakeHelpAccessAppsRepository(
            IReadOnlyCollection<HelpRegistryProjectDto>? authorizedProjects = null,
            IEnumerable<string>? accessibleCodes = null)
        {
            this.authorizedProjects = authorizedProjects ?? Array.Empty<HelpRegistryProjectDto>();
            this.accessibleCodes = new HashSet<string>(accessibleCodes ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        }

        public Task<IReadOnlyCollection<HelpRegistryProjectDto>> ListAuthorizedApplicationsAsync(
            string userId,
            HelpAuthContextDto authContext,
            bool includeArchived,
            CancellationToken cancellationToken)
        {
            var filtered = authorizedProjects
                .Where(item => includeArchived || !item.IsArchived)
                .ToArray();
            return Task.FromResult<IReadOnlyCollection<HelpRegistryProjectDto>>(filtered);
        }

        public Task<bool> HasApplicationAccessAsync(
            string userId,
            HelpAuthContextDto authContext,
            string projectCode,
            CancellationToken cancellationToken)
            => Task.FromResult(authContext.IsPlatformAdmin || accessibleCodes.Contains(projectCode));
    }
}
