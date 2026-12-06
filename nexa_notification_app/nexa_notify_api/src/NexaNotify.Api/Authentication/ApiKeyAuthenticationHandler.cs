using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using NexaNotify.Application.Services;

namespace NexaNotify.Api.Authentication;

public sealed class ApiKeyAuthenticationOptions : AuthenticationSchemeOptions
{
    public const string SchemeName = "NexaApiKey";
    public const string HeaderName = "X-Nexa-Api-Key";
}

public sealed class ApiKeyAuthenticationHandler : AuthenticationHandler<ApiKeyAuthenticationOptions>
{
    private readonly ApplicationRegistryService registry;

    public ApiKeyAuthenticationHandler(
        IOptionsMonitor<ApiKeyAuthenticationOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ApplicationRegistryService registry)
        : base(options, logger, encoder)
    {
        this.registry = registry;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ApiKeyAuthenticationOptions.HeaderName, out var values))
            return AuthenticateResult.NoResult();

        var rawKey = values.FirstOrDefault()?.Trim();
        if (string.IsNullOrWhiteSpace(rawKey))
            return AuthenticateResult.Fail("API key header is empty.");

        var validated = await registry.ValidateApiKeyAsync(rawKey, Context.RequestAborted);
        if (validated is null)
            return AuthenticateResult.Fail("Invalid, revoked, or expired API key.");

        var claims = new List<Claim>
        {
            new("sub", $"apikey:{validated.CredentialId}"),
            new("authType", "api_key"),
            new("tenantId", validated.TenantId),
            new("applicationId", validated.ApplicationId.ToString()),
            new("credentialId", validated.CredentialId.ToString()),
            new("scopes", string.Join(" ", validated.Scopes))
        };

        foreach (var scope in validated.Scopes)
            claims.Add(new Claim("scope", scope));

        var identity = new ClaimsIdentity(claims, ApiKeyAuthenticationOptions.SchemeName);
        var principal = new ClaimsPrincipal(identity);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, ApiKeyAuthenticationOptions.SchemeName));
    }
}

public sealed record CallerContext(
    string ActorId,
    string TenantId,
    bool IsApiKey,
    Guid? BoundApplicationId,
    bool IsPlatformAdmin,
    IReadOnlySet<string> Roles,
    IReadOnlySet<string> Permissions,
    IReadOnlySet<string> Scopes);

public static class CallerContextResolver
{
    private static readonly string[] PlatformRoles =
        ["PLATFORM_SUPER_ADMIN", "SUPER_ADMIN", "NEXA_ADMIN", "NEXA_APPS_ADMIN", "ADMIN"];

    public static (CallerContext? Context, string? ErrorCode, string? ErrorMessage) Resolve(
        ClaimsPrincipal user,
        HttpRequest request,
        string? requestedTenantId = null)
    {
        if (user.Identity?.IsAuthenticated != true)
            return (null, "UNAUTHORIZED", "Authentication is required.");

        var sub = user.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(sub))
            return (null, "UNAUTHORIZED", "Authenticated subject claim is missing.");

        var isApiKey = string.Equals(user.FindFirst("authType")?.Value, "api_key", StringComparison.OrdinalIgnoreCase);
        var roles = SplitClaims(user.FindFirst("roles")?.Value);
        var permissions = SplitClaims(user.FindFirst("permissions")?.Value);
        var scopes = SplitClaims(user.FindFirst("scopes")?.Value);
        var isPlatformAdmin = !isApiKey && roles.Any(r => PlatformRoles.Contains(r, StringComparer.OrdinalIgnoreCase));

        var claimTenant = user.FindFirst("tenantId")?.Value?.Trim();
        var headerTenant = request.Headers["X-Nexa-Tenant-Id"].FirstOrDefault()?.Trim();
        var candidateTenant = !string.IsNullOrWhiteSpace(requestedTenantId)
            ? requestedTenantId.Trim()
            : (!string.IsNullOrWhiteSpace(headerTenant) ? headerTenant : claimTenant);

        if (isApiKey)
        {
            if (string.IsNullOrWhiteSpace(claimTenant))
                return (null, "FORBIDDEN", "API key has no bound tenant.");
            if (!string.IsNullOrWhiteSpace(candidateTenant) && !string.Equals(candidateTenant, claimTenant, StringComparison.OrdinalIgnoreCase))
                return (null, "TENANT_ISOLATION_VIOLATION", "API key cannot access another tenant.");
            candidateTenant = claimTenant;
        }
        else if (!isPlatformAdmin && !string.IsNullOrWhiteSpace(claimTenant) && !string.IsNullOrWhiteSpace(candidateTenant) &&
                 !string.Equals(claimTenant, candidateTenant, StringComparison.OrdinalIgnoreCase))
        {
            return (null, "TENANT_ISOLATION_VIOLATION", "Cross-tenant access is forbidden.");
        }

        if (string.IsNullOrWhiteSpace(candidateTenant))
            candidateTenant = "default";

        Guid? boundAppId = Guid.TryParse(user.FindFirst("applicationId")?.Value, out var parsedAppId) ? parsedAppId : null;
        return (new CallerContext(sub, candidateTenant, isApiKey, isApiKey ? boundAppId : null, isPlatformAdmin, roles, permissions, scopes), null, null);
    }

    public static bool CanManageConfig(CallerContext ctx)
    {
        if (ctx.IsApiKey) return false;
        if (ctx.IsPlatformAdmin) return true;
        return ctx.Roles.Any(r => r.Contains("ADMIN", StringComparison.OrdinalIgnoreCase) || r.Contains("OWNER", StringComparison.OrdinalIgnoreCase))
            || ctx.Permissions.Any(p => p.StartsWith("NOTIFY_", StringComparison.OrdinalIgnoreCase));
    }

    private static IReadOnlySet<string> SplitClaims(string? raw) =>
        string.IsNullOrWhiteSpace(raw)
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(raw.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.OrdinalIgnoreCase);
}
