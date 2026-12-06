using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaService.Application.Features.Auth.Commands;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ControllerBase
{
    private readonly RegisterUserCommand registerUser;
    private readonly ValidateCredentialsCommand validateCredentials;
    private readonly ITokenService tokenService;
    private readonly ExternalLoginCommand externalLogin;
    private readonly VerificationRecoveryCommand recovery;
    private readonly RbacCommand rbac;
    private readonly AccountCommand account;
    private readonly AuditCommand audit;
    private readonly ILogger<AuthController> logger;

    public AuthController(RegisterUserCommand registerUser, ValidateCredentialsCommand validateCredentials, ITokenService tokenService, ExternalLoginCommand externalLogin, VerificationRecoveryCommand recovery, RbacCommand rbac, AccountCommand account, AuditCommand audit, ILogger<AuthController> logger)
    {
        this.registerUser = registerUser;
        this.validateCredentials = validateCredentials;
        this.tokenService = tokenService;
        this.externalLogin = externalLogin;
        this.recovery = recovery;
        this.rbac = rbac;
        this.account = account;
        this.audit = audit;
        this.logger = logger;
    }

    [Authorize(Policy = "Permission:AUDIT_VIEW")]
    [HttpGet("audit/search")]
    public async Task<IActionResult> SearchAudit(
        [FromQuery] string? userId,
        [FromQuery] string? actorUserId,
        [FromQuery] string? applicationId,
        [FromQuery] string? tenantId,
        [FromQuery] string? eventType,
        [FromQuery] string? outcome,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var callerId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(callerId)) return Unauthorized();

        var effective = await rbac.GetEffectivePermissionsAsync(callerId, cancellationToken);
        if (!effective.Active)
            return StatusCode(StatusCodes.Status403Forbidden);

        var platformScoped = effective.Roles.Any(role => role.ScopeType == "PLATFORM");
        if (!platformScoped)
        {
            if (!string.IsNullOrWhiteSpace(tenantId) && !effective.Roles.Any(role => role.ScopeType == "TENANT" && role.TenantId == tenantId))
                return StatusCode(StatusCodes.Status403Forbidden);
            if (!string.IsNullOrWhiteSpace(applicationId) && !effective.Roles.Any(role => role.ScopeType == "APPLICATION" && role.ApplicationId == applicationId))
                return StatusCode(StatusCodes.Status403Forbidden);
        }

        var entries = await audit.SearchAsync(new AuditSearchRequest(
            userId, actorUserId, applicationId, tenantId, eventType, outcome,
            fromUtc?.ToUniversalTime(), toUtc?.ToUniversalTime(), page, pageSize), cancellationToken);

        return Ok(new { success = true, data = entries, error = (object?)null });
    }

    [Authorize(Policy = "Permission:ROLE_VIEW")]
    [HttpGet("roles")]
    public async Task<IActionResult> GetRoles(CancellationToken cancellationToken)
    {
        var roles = await rbac.ListRolesAsync(cancellationToken);
        return Ok(new { success = true, data = roles, error = (object?)null });
    }

    [Authorize]
    [HttpGet("users/{userId}/roles")]
    public async Task<IActionResult> GetUserRoles(string userId, CancellationToken cancellationToken)
    {
        var callerId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(callerId)) return Unauthorized();
        if (!string.Equals(callerId, userId, StringComparison.Ordinal))
        {
            var caller = await rbac.GetEffectivePermissionsAsync(callerId, cancellationToken);
            if (!caller.Permissions.Contains("USER_VIEW"))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, data = (object?)null, error = new { code = "FORBIDDEN", message = "You do not have permission to view this user" } });
        }
        var assignments = await rbac.ListAssignmentsAsync(userId, cancellationToken);
        return Ok(new { success = true, data = assignments, error = (object?)null });
    }

    [Authorize]
    [HttpGet("users/{userId}/permissions")]
    public async Task<IActionResult> GetEffectivePermissions(string userId, CancellationToken cancellationToken)
    {
        var callerId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(callerId)) return Unauthorized();
        if (!string.Equals(callerId, userId, StringComparison.Ordinal))
        {
            var caller = await rbac.GetEffectivePermissionsAsync(callerId, cancellationToken);
            if (!caller.Permissions.Contains("USER_VIEW"))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, data = (object?)null, error = new { code = "FORBIDDEN", message = "You do not have permission to view this user" } });
        }
        var effective = await rbac.GetEffectivePermissionsAsync(userId, cancellationToken);
        return Ok(new { success = true, data = effective, error = (object?)null });
    }

    [Authorize(Policy = "Permission:USER_ASSIGN_ROLE")]
    [HttpPost("users/{userId}/roles")]
    public async Task<IActionResult> AssignRole(string userId, [FromBody] AssignRoleRequest request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId)) return Unauthorized();
        var assignment = await rbac.AssignRoleAsync(actorId, userId, request, cancellationToken);
        if (assignment is null)
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "ROLE_ASSIGNMENT_FAILED", message = "Role assignment is invalid or not authorized" } });
        return StatusCode(StatusCodes.Status201Created, new { success = true, data = assignment, error = (object?)null });
    }

    [Authorize(Policy = "Permission:USER_ASSIGN_ROLE")]
    [HttpDelete("users/{userId}/roles/{assignmentId}")]
    public async Task<IActionResult> RevokeRole(string userId, Guid assignmentId, [FromBody] RevokeRoleRequest? request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId)) return Unauthorized();
        var revoked = await rbac.RevokeRoleAsync(actorId, userId, assignmentId, request?.Reason, cancellationToken);
        if (!revoked)
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "ROLE_REVOCATION_FAILED", message = "Role revocation is invalid or not authorized" } });
        return Ok(new { success = true, data = (object?)null, error = (object?)null });
    }

    [Authorize(Policy = "Permission:PERMISSION_MANAGE")]
    [HttpPost("roles/{roleId}/permissions/{permissionId}")]
    public async Task<IActionResult> AssignPermissionToRole(string roleId, string permissionId, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        var changed = !string.IsNullOrWhiteSpace(actorId) && await rbac.AssignPermissionToRoleAsync(actorId, roleId, permissionId, cancellationToken);
        if (!changed)
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "ROLE_PERMISSION_ASSIGNMENT_FAILED", message = "Permission assignment is invalid or not authorized" } });
        return StatusCode(StatusCodes.Status201Created, new { success = true, data = (object?)null, error = (object?)null });
    }

    [Authorize(Policy = "Permission:PERMISSION_MANAGE")]
    [HttpDelete("roles/{roleId}/permissions/{permissionId}")]
    public async Task<IActionResult> RevokePermissionFromRole(string roleId, string permissionId, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        var changed = !string.IsNullOrWhiteSpace(actorId) && await rbac.RevokePermissionFromRoleAsync(actorId, roleId, permissionId, cancellationToken);
        if (!changed)
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "ROLE_PERMISSION_REVOCATION_FAILED", message = "Permission revocation is invalid or not authorized" } });
        return Ok(new { success = true, data = (object?)null, error = (object?)null });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetMyProfile(CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var profile = await account.GetProfileAsync(userId, cancellationToken);
        return profile is null ? NotFound() : Ok(new { success = true, data = profile, error = (object?)null });
    }

    [Authorize]
    [HttpPatch("me")]
    public async Task<IActionResult> UpdateMyProfile([FromBody] UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var updated = await account.UpdateProfileAsync(userId, request, cancellationToken);
        return updated
            ? Ok(new { success = true, data = (object?)null, error = (object?)null })
            : BadRequest(new { success = false, data = (object?)null, error = new { code = "PROFILE_UPDATE_FAILED", message = "Profile update is invalid" } });
    }

    [Authorize]
    [HttpPost("me/change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var changed = await account.ChangePasswordAsync(userId, request, cancellationToken);
        return changed
            ? Ok(new { success = true, data = (object?)null, error = (object?)null })
            : BadRequest(new { success = false, data = (object?)null, error = new { code = "PASSWORD_CHANGE_FAILED", message = "Current password is invalid or new password is too short" } });
    }

    [Authorize]
    [HttpPost("me/change-email")]
    public async Task<IActionResult> RequestEmailChange([FromBody] RequestEmailChangeRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var (success, _) = await account.RequestEmailChangeAsync(userId, request.NewEmail, cancellationToken);
        return success
            ? Ok(new { success = true, data = (object?)null, error = (object?)null })
            : Conflict(new { success = false, data = (object?)null, error = new { code = "EMAIL_CHANGE_FAILED", message = "Email address is invalid or already in use" } });
    }

    [Authorize(Policy = "Permission:USER_CREATE")]
    [HttpPost("users")]
    public async Task<IActionResult> AdminCreateUser([FromBody] AdminCreateUserRequest request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId)) return Unauthorized();
        var created = await account.CreateUserAsync(actorId, request, cancellationToken);
        if (created is null)
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "USER_CREATE_FAILED", message = "User could not be created" } });
        return StatusCode(StatusCodes.Status201Created, new { success = true, data = created, error = (object?)null });
    }

    [Authorize(Policy = "Permission:USER_UPDATE")]
    [HttpPatch("users/{userId}")]
    public async Task<IActionResult> AdminEditUser(string userId, [FromBody] AdminEditUserRequest request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId)) return Unauthorized();
        var updated = await account.EditUserAsync(actorId, userId, request, cancellationToken);
        if (!updated)
            return NotFound(new { success = false, data = (object?)null, error = new { code = "USER_NOT_FOUND", message = "User not found" } });
        return Ok(new { success = true, data = (object?)null, error = (object?)null });
    }

    [Authorize(Policy = "Permission:USER_UPDATE")]
    [HttpPost("users/{userId}/reset-password")]
    public async Task<IActionResult> AdminResetPassword(string userId, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId)) return Unauthorized();
        var reset = await account.AdminResetPasswordAsync(actorId, userId, cancellationToken);
        if (reset is null)
            return NotFound(new { success = false, data = (object?)null, error = new { code = "USER_NOT_FOUND", message = "User not found" } });
        return Ok(new { success = true, data = reset, error = (object?)null });
    }

    [Authorize(Policy = "Permission:USER_VIEW")]
    [HttpGet("users/{userId}")]
    public async Task<IActionResult> GetUserDetails(string userId, CancellationToken cancellationToken)
    {
        var profile = await account.GetProfileAsync(userId, cancellationToken);
        if (profile is null)
            return NotFound(new { success = false, data = (object?)null, error = new { code = "USER_NOT_FOUND", message = "User not found" } });
        return Ok(new { success = true, data = profile, error = (object?)null });
    }

    [Authorize(Policy = "Permission:USER_VIEW")]
    [HttpGet("users/search")]
    public async Task<IActionResult> SearchUsers([FromQuery] string? query, [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? sort = null, [FromQuery] string? direction = null, CancellationToken cancellationToken = default)
    {
        var users = await account.SearchUsersAsync(new UserSearchRequest(query, status, page, pageSize, sort, direction), cancellationToken);
        return Ok(new { success = true, data = users, error = (object?)null });
    }

    [Authorize(Policy = "Permission:USER_DISABLE")]
    [HttpPatch("users/{userId}/status")]
    public async Task<IActionResult> SetUserStatus(string userId, [FromBody] AdminUpdateUserStatusRequest request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId)) return Unauthorized();
        var updated = await account.SetUserStatusAsync(actorId, userId, request.Status, cancellationToken);
        return updated
            ? Ok(new { success = true, data = (object?)null, error = (object?)null })
            : BadRequest(new { success = false, data = (object?)null, error = new { code = "STATUS_UPDATE_FAILED", message = "Account status is invalid or not authorized" } });
    }

    [AllowAnonymous]
    [EnableRateLimiting("recovery")]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var baseUrl = Environment.GetEnvironmentVariable("PUBLIC_ORIGIN")
            ?? HttpContext.RequestServices.GetService<IConfiguration>()?["PUBLIC_ORIGIN"]
            ?? $"{Request.Scheme}://{Request.Host}";
        await recovery.ForgotPasswordAsync(request.Email, baseUrl, cancellationToken);
        return Ok(new { success = true, data = (object?)null, error = (object?)null });
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var result = await recovery.ResetPasswordAsync(request.Email, request.Token, request.Password, cancellationToken);
        if (!result.IsSuccess)
        {
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "INVALID_OR_EXPIRED_TOKEN", message = "The password reset request is invalid or expired" } });
        }
        return Ok(new { success = true, data = (object?)null, error = (object?)null });
    }

    [AllowAnonymous]
    [EnableRateLimiting("recovery")]
    [HttpPost("verify-email/resend")]
    public async Task<IActionResult> ResendVerification([FromBody] ResendVerificationRequest request, CancellationToken cancellationToken)
    {
        var baseUrl = Environment.GetEnvironmentVariable("PUBLIC_ORIGIN")
            ?? HttpContext.RequestServices.GetService<IConfiguration>()?["PUBLIC_ORIGIN"]
            ?? $"{Request.Scheme}://{Request.Host}";
        await recovery.ResendVerificationAsync(request.Email, baseUrl, cancellationToken);
        return Ok(new { success = true, data = (object?)null, error = (object?)null });
    }

    [AllowAnonymous]
    [HttpPost("verify-email")]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        var result = await recovery.VerifyEmailAsync(request.Email, request.Token, cancellationToken);
        if (!result.IsSuccess)
        {
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "INVALID_OR_EXPIRED_TOKEN", message = "The verification request is invalid or expired" } });
        }
        return Ok(new { success = true, data = (object?)null, error = (object?)null });
    }

    [AllowAnonymous]
    [HttpGet("external/{provider}/challenge")]
    public IActionResult ExternalChallenge(string provider, [FromQuery] string? applicationCode)
    {
        if (provider is not ("google" or "microsoft-entra-id" or "linkedin"))
        {
            return NotFound(new { success = false, data = (object?)null, error = new { code = "PROVIDER_NOT_FOUND", message = "Authentication provider is unavailable" } });
        }

        var configured = provider switch
        {
            "google" => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUTH_GOOGLE_ID") ?? HttpContext.RequestServices.GetService<IConfiguration>()?["AUTH_GOOGLE_ID"]),
            "microsoft-entra-id" => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUTH_MICROSOFT_ENTRA_ID_ID") ?? HttpContext.RequestServices.GetService<IConfiguration>()?["AUTH_MICROSOFT_ENTRA_ID_ID"]),
            "linkedin" => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUTH_LINKEDIN_ID") ?? HttpContext.RequestServices.GetService<IConfiguration>()?["AUTH_LINKEDIN_ID"]),
            _ => false
        };
        if (!configured)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, data = (object?)null, error = new { code = "PROVIDER_UNCONFIGURED", message = "Authentication provider is temporarily unavailable" } });
        }

        var publicOrigin = Environment.GetEnvironmentVariable("PUBLIC_ORIGIN")
            ?? HttpContext.RequestServices.GetService<IConfiguration>()?["PUBLIC_ORIGIN"]
            ?? $"{Request.Scheme}://{Request.Host}";
        var callbackUrl = $"{publicOrigin.TrimEnd('/')}/api/auth/callback/{provider}";
        if (!string.IsNullOrWhiteSpace(applicationCode))
        {
            callbackUrl += $"?applicationCode={Uri.EscapeDataString(applicationCode)}";
        }

        var properties = new AuthenticationProperties { RedirectUri = callbackUrl };
        properties.Items["provider"] = provider;
        return Challenge(properties, provider);
    }

    [AllowAnonymous]
    [HttpGet("/api/auth/callback/{provider}")]
    public async Task<IActionResult> ExternalCallback(string provider, [FromQuery] string? applicationCode, CancellationToken cancellationToken)
    {
        if (provider is not ("google" or "microsoft-entra-id" or "linkedin"))
        {
            return NotFound(new { success = false, data = (object?)null, error = new { code = "PROVIDER_NOT_FOUND", message = "Authentication provider is unavailable" } });
        }

        var authenticateResult = await HttpContext.AuthenticateAsync(provider);
        if (!authenticateResult.Succeeded || authenticateResult.Principal is null)
        {
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "EXTERNAL_AUTH_FAILED", message = "External authentication failed or was cancelled" } });
        }

        var subject = authenticateResult.Principal.FindFirst("sub")?.Value
            ?? authenticateResult.Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var email = authenticateResult.Principal.FindFirst("email")?.Value
            ?? authenticateResult.Principal.FindFirst(ClaimTypes.Email)?.Value;
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(email))
        {
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "INVALID_EXTERNAL_IDENTITY", message = "External identity could not be validated" } });
        }

        var request = new ExternalLoginRequest(
            provider,
            subject,
            email,
            authenticateResult.Principal.FindFirst("name")?.Value ?? authenticateResult.Principal.FindFirst(ClaimTypes.Name)?.Value,
            authenticateResult.Principal.FindFirst("given_name")?.Value,
            authenticateResult.Principal.FindFirst("family_name")?.Value,
            authenticateResult.Principal.FindFirst("picture")?.Value,
            applicationCode);

        var result = await externalLogin.ExecuteAsync(request, cancellationToken);
        if (result.ErrorCode == "EMAIL_TAKEN_OR_NOT_LINKABLE")
        {
            return Conflict(new { success = false, data = (object?)null, error = new { code = "EMAIL_TAKEN", message = "This email is already associated with an account" } });
        }
        if (result.ErrorCode is not null)
        {
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "EXTERNAL_AUTH_FAILED", message = "External authentication could not be completed" } });
        }

        return Ok(new { success = true, data = result.Response, error = (object?)null });
    }

    [AllowAnonymous]
    [EnableRateLimiting("email-lookup")]
    [HttpPost("lookup-email")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(object), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(object), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> LookupEmail([FromBody] EmailLookupRequest request, CancellationToken cancellationToken)
    {
        var configuredProviders = new List<string>();
        var config = HttpContext.RequestServices.GetService<IConfiguration>();
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUTH_GOOGLE_ID") ?? config?["AUTH_GOOGLE_ID"]))
            configuredProviders.Add("google");
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUTH_MICROSOFT_ENTRA_ID_ID") ?? config?["AUTH_MICROSOFT_ENTRA_ID_ID"]))
            configuredProviders.Add("microsoft-entra-id");
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUTH_LINKEDIN_ID") ?? config?["AUTH_LINKEDIN_ID"]))
            configuredProviders.Add("linkedin");

        var result = await validateCredentials.LookupEmailAsync(request?.Email, configuredProviders, cancellationToken);
        if (result.InvalidFormat)
        {
            return BadRequest(new
            {
                success = false,
                data = (object?)null,
                error = new { code = "INVALID_EMAIL", message = result.Message ?? "Invalid email address." }
            });
        }

        return Ok(new
        {
            success = true,
            data = new
            {
                found = result.Found,
                hasPassword = result.HasPassword,
                providers = result.Providers,
                message = result.Message
            },
            error = (object?)null
        });
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(object), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(object), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await validateCredentials.ExecuteAsync(request, cancellationToken);

            if (result.ErrorCode == "INACTIVE_ACCOUNT")
            {
                return Unauthorized(new { success = false, data = (object?)null, error = new { code = "INACTIVE_ACCOUNT", message = "Your account is inactive. Please contact the administrator." } });
            }

            if (result.ErrorCode == "INVALID_CREDENTIALS")
            {
                return Unauthorized(new { success = false, data = (object?)null, error = new { code = "INVALID_CREDENTIALS", message = "Invalid credentials" } });
            }

            return Ok(new { success = true, data = result.User, error = (object?)null });
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Authentication login failed for request correlation {CorrelationId}", HttpContext.TraceIdentifier);
            return StatusCode(StatusCodes.Status500InternalServerError, new { success = false, data = (object?)null, error = new { code = "INTERNAL_ERROR", message = "Authentication could not be completed." } });
        }
    }

    [Authorize]
    [HttpPost("token")]
    public async Task<IActionResult> IssueToken([FromBody] IssueTokenRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(request.ApplicationCode))
        {
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });
        }

        var tokens = await tokenService.IssueAsync(userId, request.ApplicationCode, cancellationToken);
        if (tokens is null)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { success = false, data = (object?)null, error = new { code = "ACCESS_DENIED", message = "Access denied or suspended" } });
        }

        return Ok(new { success = true, data = new { accessToken = tokens.AccessToken, refreshTokenId = tokens.RefreshTokenId, refreshToken = tokens.RefreshToken }, error = (object?)null });
    }

    [AllowAnonymous]
    [HttpPost("token/refresh")]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.TokenId) || string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "INVALID_TOKEN", message = "Invalid or expired token" } });
        }

        var tokens = await tokenService.RefreshAsync(request.TokenId, request.RefreshToken, cancellationToken);
        if (tokens is null)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { success = false, data = (object?)null, error = new { code = "INVALID_TOKEN", message = "Invalid, expired or compromised token" } });
        }

        return Ok(new { success = true, data = new { accessToken = tokens.AccessToken, refreshTokenId = tokens.RefreshTokenId, refreshToken = tokens.RefreshToken }, error = (object?)null });
    }

    [HttpPost("token/revoke")]
    public async Task<IActionResult> RevokeToken([FromBody] RevokeTokenRequest request, CancellationToken cancellationToken)
    {
        var userId = User.Identity?.IsAuthenticated == true ? User.FindFirst("sub")?.Value : null;
        var revoked = await tokenService.RevokeAsync(request.TokenId, userId, request.RefreshToken, cancellationToken);
        if (!revoked)
        {
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "REVOKE_FAILED", message = "Could not revoke token" } });
        }

        return Ok(new { success = true, data = (object?)null, error = (object?)null });
    }

    [Authorize]
    [HttpPost("logout")]
    [HttpGet("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value;
        var applicationId = User.FindFirst("applicationId")?.Value;
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(applicationId))
        {
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });
        }

        await tokenService.RevokeUserFamilyAsync(userId, applicationId, cancellationToken);
        return Ok(new { success = true, data = (object?)null, error = (object?)null });
    }

    [HttpPost("register")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(object), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(object), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(object), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Register([FromBody] RegisterUserRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await registerUser.ExecuteAsync(request, cancellationToken);

            if (result.ErrorCode == "INVALID_INPUT")
            {
                return BadRequest(new { success = false, data = (object?)null, error = new { code = "INVALID_INPUT", message = "Invalid input or password too short (min 8 chars)." } });
            }

            if (result.ErrorCode == "EMAIL_TAKEN")
            {
                return Conflict(new { success = false, data = (object?)null, error = new { code = "EMAIL_TAKEN", message = "A user with this email address already exists." } });
            }

            if (result.User is null)
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new { success = false, data = (object?)null, error = new { code = "INTERNAL_ERROR", message = "Registration could not be completed." } });
            }

            return StatusCode(StatusCodes.Status201Created, new { success = true, data = result.User, error = (object?)null });
        }
        catch (InvalidOperationException exception) when (exception.Message is "IdentityApplicationNotSeeded" or "DefaultUserRoleNotSeeded")
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, data = (object?)null, error = new { code = "REGISTRATION_UNAVAILABLE", message = "Registration is temporarily unavailable." } });
        }
        catch
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { success = false, data = (object?)null, error = new { code = "INTERNAL_ERROR", message = "Registration could not be completed." } });
        }
    }
}
