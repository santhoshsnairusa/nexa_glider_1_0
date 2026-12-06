namespace NexaService.Application.Features.Apps;

public sealed record HelpAuthContextDto(
    bool IsActive,
    bool IsPlatformAdmin,
    IReadOnlyCollection<string> ActiveTenantIds,
    IReadOnlyCollection<string> AuthApplicationIds,
    IReadOnlyCollection<string> AuthApplicationCodes);

public sealed record AuthorizedHelpRegistryResult(
    IReadOnlyCollection<HelpRegistryProjectDto> Projects,
    IReadOnlyCollection<string> AuthorizedProjectCodes,
    bool IsPlatformAdmin);

public sealed record HelpProjectAuthorizationResult(
    bool IsAuthorized,
    string? ProjectCode,
    string? ErrorCode = null,
    string? ErrorMessage = null);

public interface IHelpAccessAuthRepository
{
    Task<HelpAuthContextDto> GetUserHelpAuthContextAsync(
        string userId,
        IReadOnlyCollection<string> jwtRoles,
        CancellationToken cancellationToken);
}

public interface IHelpAccessAppsRepository
{
    Task<IReadOnlyCollection<HelpRegistryProjectDto>> ListAuthorizedApplicationsAsync(
        string userId,
        HelpAuthContextDto authContext,
        bool includeArchived,
        CancellationToken cancellationToken);

    Task<bool> HasApplicationAccessAsync(
        string userId,
        HelpAuthContextDto authContext,
        string projectCode,
        CancellationToken cancellationToken);
}

public sealed class HelpAccessCommand
{
    private static readonly string[] AuthProjectAliases = ["nexa-auth", "NEX-IDENTITY"];
    private static readonly string[] ManagerProjectAliases = ["nexa-manager", "NEX-APPS-MANAGER", "NEXA-MANAGER", "NEXA_MANAGER"];
    private static readonly string[] LegacyPortalAliases = ["nexa-legacy-portal"];

    private readonly IHelpAccessAuthRepository authRepository;
    private readonly IHelpAccessAppsRepository appsRepository;

    public HelpAccessCommand(
        IHelpAccessAuthRepository authRepository,
        IHelpAccessAppsRepository appsRepository)
    {
        this.authRepository = authRepository;
        this.appsRepository = appsRepository;
    }

    public async Task<AuthorizedHelpRegistryResult?> GetAuthorizedRegistryAsync(
        string userId,
        IReadOnlyCollection<string> jwtRoles,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return null;

        var authContext = await authRepository.GetUserHelpAuthContextAsync(userId, jwtRoles, cancellationToken);
        if (!authContext.IsActive)
            return null;

        var projects = await appsRepository.ListAuthorizedApplicationsAsync(userId, authContext, includeArchived, cancellationToken);
        var authorizedCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var project in projects)
        {
            if (!string.IsNullOrWhiteSpace(project.ProjectCode))
                authorizedCodes.Add(project.ProjectCode.Trim());
        }

        foreach (var authCode in authContext.AuthApplicationCodes)
        {
            if (!string.IsNullOrWhiteSpace(authCode))
                authorizedCodes.Add(authCode.Trim());
        }

        if (authContext.IsPlatformAdmin)
        {
            authorizedCodes.Add("nexa-manager");
            authorizedCodes.Add("nexa-auth");
            if (includeArchived)
                authorizedCodes.Add("nexa-legacy-portal");
        }
        else
        {
            if (ContainsAny(authorizedCodes, AuthProjectAliases))
                authorizedCodes.Add("nexa-auth");
            if (ContainsAny(authorizedCodes, ManagerProjectAliases))
                authorizedCodes.Add("nexa-manager");
            if (includeArchived && ContainsAny(authorizedCodes, LegacyPortalAliases))
                authorizedCodes.Add("nexa-legacy-portal");
        }

        return new AuthorizedHelpRegistryResult(
            projects,
            authorizedCodes.OrderBy(code => code, StringComparer.OrdinalIgnoreCase).ToArray(),
            authContext.IsPlatformAdmin);
    }

    public async Task<HelpProjectAuthorizationResult> AuthorizeProjectAsync(
        string userId,
        IReadOnlyCollection<string> jwtRoles,
        string projectCode,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return new(false, null, "UNAUTHORIZED", "Authentication required.");

        var normalizedCode = projectCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedCode))
            return new(false, null, "INVALID_PROJECT_CODE", "Project code is required.");

        var authContext = await authRepository.GetUserHelpAuthContextAsync(userId, jwtRoles, cancellationToken);
        if (!authContext.IsActive)
            return new(false, normalizedCode, "UNAUTHORIZED", "Active user session is required.");

        if (authContext.IsPlatformAdmin)
            return new(true, normalizedCode);

        // Built-in Nexa platform project alias checks
        if (string.Equals(normalizedCode, "nexa-auth", StringComparison.OrdinalIgnoreCase))
        {
            if (AuthProjectAliases.Any(alias => authContext.AuthApplicationCodes.Contains(alias, StringComparer.OrdinalIgnoreCase)) ||
                await appsRepository.HasApplicationAccessAsync(userId, authContext, normalizedCode, cancellationToken) ||
                await appsRepository.HasApplicationAccessAsync(userId, authContext, "NEX-IDENTITY", cancellationToken))
            {
                return new(true, normalizedCode);
            }
            return new(false, normalizedCode, "HELP_ACCESS_DENIED", "You are not authorized to access help for this application.");
        }

        if (string.Equals(normalizedCode, "nexa-manager", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var alias in ManagerProjectAliases)
            {
                if (authContext.AuthApplicationCodes.Contains(alias, StringComparer.OrdinalIgnoreCase) ||
                    await appsRepository.HasApplicationAccessAsync(userId, authContext, alias, cancellationToken))
                {
                    return new(true, normalizedCode);
                }
            }
            return new(false, normalizedCode, "HELP_ACCESS_DENIED", "You are not authorized to access help for this application.");
        }

        if (authContext.AuthApplicationCodes.Contains(normalizedCode, StringComparer.OrdinalIgnoreCase) ||
            await appsRepository.HasApplicationAccessAsync(userId, authContext, normalizedCode, cancellationToken))
        {
            return new(true, normalizedCode);
        }

        return new(false, normalizedCode, "HELP_ACCESS_DENIED", "You are not authorized to access help for this application.");
    }

    private static bool ContainsAny(HashSet<string> values, IEnumerable<string> candidates)
        => candidates.Any(values.Contains);
}
