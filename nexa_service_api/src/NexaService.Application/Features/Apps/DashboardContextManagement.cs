namespace NexaService.Application.Features.Apps;

public sealed record DashboardUserIdentityDto(
    string Id,
    string Email,
    string DisplayName,
    string Status);

public sealed record DashboardTenantMembershipDto(
    string TenantId,
    string TenantCode,
    string TenantName,
    string Status,
    bool IsOwner,
    bool IsTenantAdmin,
    bool CanManageUsers,
    bool CanManageSubscriptions,
    IReadOnlyCollection<string> Roles);

public sealed record DashboardEnrichedApplicationDto(
    string ApplicationId,
    string ApplicationCode,
    string ApplicationName,
    string? IconUrl,
    string TenantId,
    string TenantName,
    string? PackageId,
    string? PackageCode,
    string? PackageName,
    string AccessStatus,
    string SubscriptionStatus,
    DateTime? ExpiresAt,
    bool ExpiringSoon,
    string? LaunchUrl,
    bool CanManageUsers,
    bool CanRenewSubscription,
    bool CanAdministerApplication,
    string? RoleCode,
    string? ReviewNotes);

public sealed record UserDashboardContextDto(
    DashboardUserIdentityDto User,
    bool IsPlatformAdmin,
    bool IsApplicationAdmin,
    bool IsSubscriber,
    bool CanManageBilling,
    string DefaultScope,
    IReadOnlyCollection<string> AvailableScopes,
    IReadOnlyCollection<string> EffectiveRoles,
    IReadOnlyCollection<string> EffectivePermissions,
    IReadOnlyCollection<string> AdministeredApplicationIds,
    IReadOnlyCollection<DashboardTenantMembershipDto> Tenants,
    IReadOnlyCollection<DashboardEnrichedApplicationDto> Applications);

public sealed record DashboardAuthContextSnapshot(
    DashboardUserIdentityDto? User,
    bool IsPlatformAdmin,
    bool HasExplicitBillingPermission,
    IReadOnlyCollection<string> EffectiveRoles,
    IReadOnlyCollection<string> EffectivePermissions,
    IReadOnlyCollection<string> AdministeredAuthApplicationIds,
    IReadOnlyCollection<string> AdministeredAuthApplicationCodes,
    IReadOnlyCollection<DashboardTenantMembershipDto> Tenants,
    IReadOnlyCollection<OnboardingTenantDto> OnboardingTenants,
    IReadOnlySet<Guid> AdminTenantIds);

public interface IDashboardContextAuthRepository
{
    Task<DashboardAuthContextSnapshot> GetAuthContextAsync(
        string userId,
        IReadOnlyCollection<string> jwtRoles,
        CancellationToken cancellationToken);
}

public interface IDashboardContextAppsRepository
{
    Task<bool> HasSubscriberRecordAsync(string userId, CancellationToken cancellationToken);

    Task<IReadOnlyCollection<string>> ResolveAdministeredApplicationIdsAsync(
        string userId,
        IReadOnlyCollection<string> authApplicationIds,
        IReadOnlyCollection<string> authApplicationCodes,
        IReadOnlyCollection<string> activeTenantIds,
        CancellationToken cancellationToken);
}

public sealed class DashboardContextCommand
{
    private readonly IDashboardContextAuthRepository authRepository;
    private readonly IDashboardContextAppsRepository appsRepository;
    private readonly ISubscriberOnboardingRepository onboardingRepository;

    public DashboardContextCommand(
        IDashboardContextAuthRepository authRepository,
        IDashboardContextAppsRepository appsRepository,
        ISubscriberOnboardingRepository onboardingRepository)
    {
        this.authRepository = authRepository;
        this.appsRepository = appsRepository;
        this.onboardingRepository = onboardingRepository;
    }

    public async Task<UserDashboardContextDto?> GetUserDashboardContextAsync(
        string userId,
        IReadOnlyCollection<string> jwtRoles,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return null;

        var authSnapshot = await authRepository.GetAuthContextAsync(userId, jwtRoles, cancellationToken);
        if (authSnapshot.User is null || !string.Equals(authSnapshot.User.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            return null;

        var isSubscriber = await appsRepository.HasSubscriberRecordAsync(userId, cancellationToken);
        var activeTenantIds = authSnapshot.Tenants
            .Where(t => string.Equals(t.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            .Select(t => t.TenantId)
            .ToArray();

        // Subscriber status NEVER automatically grants application-admin permissions.
        var administeredAppIds = authSnapshot.IsPlatformAdmin
            ? Array.Empty<string>()
            : await appsRepository.ResolveAdministeredApplicationIdsAsync(
                userId,
                authSnapshot.AdministeredAuthApplicationIds,
                authSnapshot.AdministeredAuthApplicationCodes,
                activeTenantIds,
                cancellationToken);

        var isApplicationAdmin = !authSnapshot.IsPlatformAdmin && administeredAppIds.Count > 0;
        var administeredSet = administeredAppIds.ToHashSet(StringComparer.Ordinal);

        var rawApplications = await onboardingRepository.ListDashboardApplicationsAsync(
            userId,
            authSnapshot.OnboardingTenants,
            authSnapshot.AdminTenantIds,
            cancellationToken);

        var tenantById = authSnapshot.Tenants.ToDictionary(t => t.TenantId, StringComparer.OrdinalIgnoreCase);

        var enrichedApps = rawApplications.Select(app =>
        {
            tenantById.TryGetValue(app.TenantId, out var tenantMembership);
            var canManageSubInTenant = authSnapshot.IsPlatformAdmin || (tenantMembership?.CanManageSubscriptions ?? false);
            var needsRenewal = app.AccessStatus is "EXPIRED" or "SUSPENDED" or "PENDING";
            var canRenew = canManageSubInTenant && needsRenewal;
            var canAdminApp = authSnapshot.IsPlatformAdmin || administeredSet.Contains(app.ApplicationId);
            // Enforce launch URL strictly only when access is ACTIVE and backend provided a registry URL
            var launchUrl = string.Equals(app.AccessStatus, "ACTIVE", StringComparison.OrdinalIgnoreCase)
                ? app.LaunchUrl
                : null;

            return new DashboardEnrichedApplicationDto(
                app.ApplicationId,
                app.ApplicationCode,
                app.ApplicationName,
                app.IconUrl,
                app.TenantId,
                app.TenantName,
                app.PackageId,
                app.PackageCode,
                app.PackageName,
                app.AccessStatus,
                app.SubscriptionStatus,
                app.ExpiresAt,
                app.ExpiringSoon,
                launchUrl,
                authSnapshot.IsPlatformAdmin || app.CanManageUsers,
                canRenew,
                canAdminApp,
                app.RequestedRole,
                app.ReviewNotes);
        }).ToArray();

        var canManageBilling = authSnapshot.IsPlatformAdmin ||
                               authSnapshot.HasExplicitBillingPermission ||
                               authSnapshot.Tenants.Any(t => t.CanManageSubscriptions);

        var hasTenantOwnerScope = authSnapshot.Tenants.Any(t => t.IsOwner || t.IsTenantAdmin) || isSubscriber;

        var scopes = new List<string>();
        if (authSnapshot.IsPlatformAdmin)
            scopes.Add("PLATFORM_ADMIN");
        if (isApplicationAdmin)
            scopes.Add("APPLICATION_ADMIN");
        if (hasTenantOwnerScope)
            scopes.Add("TENANT_OWNER");
        scopes.Add("APPLICATION_USER");

        var defaultScope = scopes[0];

        return new UserDashboardContextDto(
            authSnapshot.User,
            authSnapshot.IsPlatformAdmin,
            isApplicationAdmin,
            isSubscriber,
            canManageBilling,
            defaultScope,
            scopes,
            authSnapshot.EffectiveRoles,
            authSnapshot.EffectivePermissions,
            administeredAppIds,
            authSnapshot.Tenants,
            enrichedApps);
    }
}
