using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaService.Application.Features.Apps;

namespace NexaService.Api.Controllers;

[ApiController]
[Authorize]
public sealed class OnboardingController : ControllerBase
{
    private readonly SubscriberTenantOnboardingCommand onboarding;
    private readonly DashboardContextCommand dashboardContext;
    private readonly IAuthorizationService authorizationService;

    public OnboardingController(
        SubscriberTenantOnboardingCommand onboarding,
        DashboardContextCommand dashboardContext,
        IAuthorizationService authorizationService)
    {
        this.onboarding = onboarding;
        this.dashboardContext = dashboardContext;
        this.authorizationService = authorizationService;
    }

    [HttpGet("/api/apps/dashboard/context")]
    public async Task<IActionResult> GetDashboardContext(CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var jwtRoles = User.FindAll("roles")
            .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var context = await dashboardContext.GetUserDashboardContextAsync(actorId, jwtRoles, cancellationToken);
        if (context is null)
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Active user session is required."));

        return Ok(new { success = true, data = context, error = (object?)null });
    }

    [HttpGet("/api/apps/onboarding/eligible-applications")]
    public async Task<IActionResult> ListEligibleApplications(CancellationToken cancellationToken)
    {
        var apps = await onboarding.ListEligibleApplicationsAsync(cancellationToken);
        return Ok(new { success = true, data = apps, error = (object?)null });
    }

    [HttpGet("/api/apps/onboarding/my-subscribers")]
    public async Task<IActionResult> ListMySubscribers(CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var items = await onboarding.ListMySubscribersAsync(actorId, cancellationToken);
        return Ok(new { success = true, data = items, error = (object?)null });
    }

    [HttpGet("/api/apps/onboarding/my-tenants")]
    public async Task<IActionResult> ListMyTenants(CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var items = await onboarding.ListMyTenantsAsync(actorId, cancellationToken);
        return Ok(new { success = true, data = items, error = (object?)null });
    }

    [HttpPost("/api/apps/onboarding/subscribers")]
    public async Task<IActionResult> RegisterSubscriber([FromBody] RegisterSubscriberRequest request, CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await onboarding.RegisterSubscriberAsync(request, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status201Created);
    }

    [HttpPost("/api/apps/onboarding/tenants")]
    public async Task<IActionResult> RegisterAdditionalTenant([FromBody] RegisterTenantRequest request, CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await onboarding.RegisterAdditionalTenantAsync(request, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status201Created);
    }

    [HttpPost("/api/apps/onboarding/subscription-requests/revalidate")]
    public async Task<IActionResult> RevalidateSubscriptionPackage(
        [FromBody] RevalidateSubscriptionPackageRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await onboarding.RevalidateSubscriptionPackageAsync(request, cancellationToken);
        return Ok(new { success = true, data = result, error = (object?)null });
    }

    [HttpPost("/api/apps/onboarding/tenants/{tenantId:guid}/application-requests")]
    public async Task<IActionResult> SubmitTenantApplicationRequests(
        Guid tenantId,
        [FromBody] SubmitTenantApplicationRequestsRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await onboarding.SubmitTenantApplicationRequestsAsync(tenantId, request, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status201Created);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpGet("/api/apps/approvals/pending")]
    public async Task<IActionResult> GetPendingApprovals([FromQuery] string? status, CancellationToken cancellationToken)
    {
        var summary = await onboarding.GetPendingApprovalsAsync(status, cancellationToken);
        return Ok(new { success = true, data = summary, error = (object?)null });
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpGet("/api/apps/approvals/history")]
    public async Task<IActionResult> GetApprovalHistory(
        [FromQuery] string? entityType,
        [FromQuery] string? entityId,
        [FromQuery] string? tenantId,
        CancellationToken cancellationToken)
    {
        var history = await onboarding.GetApprovalHistoryAsync(entityType, entityId, tenantId, cancellationToken);
        return Ok(new { success = true, data = history, error = (object?)null });
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("/api/apps/approvals/subscribers/{subscriberId}/approve")]
    public async Task<IActionResult> ApproveSubscriber(
        string subscriberId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ApprovalDecisionRequest? body,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await onboarding.DecideSubscriberAsync(subscriberId, true, body?.Comments, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("/api/apps/approvals/subscribers/{subscriberId}/reject")]
    public async Task<IActionResult> RejectSubscriber(
        string subscriberId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ApprovalDecisionRequest? body,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await onboarding.DecideSubscriberAsync(subscriberId, false, body?.Comments, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("/api/apps/approvals/tenants/{tenantId:guid}/approve")]
    public async Task<IActionResult> ApproveTenant(
        Guid tenantId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ApprovalDecisionRequest? body,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await onboarding.DecideTenantAsync(tenantId, true, body?.Comments, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("/api/apps/approvals/tenants/{tenantId:guid}/reject")]
    public async Task<IActionResult> RejectTenant(
        Guid tenantId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ApprovalDecisionRequest? body,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await onboarding.DecideTenantAsync(tenantId, false, body?.Comments, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("/api/apps/approvals/applications/{requestId}/approve")]
    public async Task<IActionResult> ApproveApplicationRequest(
        string requestId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ApprovalDecisionRequest? body,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await onboarding.ApproveApplicationRequestAsync(requestId, body?.Comments, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("/api/apps/approvals/applications/{requestId}/reject")]
    public async Task<IActionResult> RejectApplicationRequest(
        string requestId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ApprovalDecisionRequest? body,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await onboarding.RejectApplicationRequestAsync(requestId, body?.Comments, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [HttpGet("/api/apps/dashboard/applications")]
    public async Task<IActionResult> GetDashboardApplications(CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var items = await onboarding.GetUserDashboardApplicationsAsync(actorId, cancellationToken);
        return Ok(new { success = true, data = items, error = (object?)null });
    }

    [HttpGet("/api/apps/dashboard/tenants/{tenantId:guid}/applications/{applicationId}/authorize")]
    public async Task<IActionResult> AuthorizeLaunch(Guid tenantId, string applicationId, CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await onboarding.AuthorizeLaunchAsync(actorId, tenantId, applicationId, cancellationToken);
        if (!result.Allowed)
            return StatusCode(StatusCodes.Status403Forbidden, new { success = false, data = result, error = new { code = result.ReasonCode ?? "ACCESS_DENIED", message = result.Message ?? "Access denied." } });

        return Ok(new { success = true, data = result, error = (object?)null });
    }

    [HttpGet("/api/apps/tenants/{tenantId:guid}/members")]
    public async Task<IActionResult> ListTenantMembers(Guid tenantId, CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var isPlatformAdmin = await IsPlatformAppsAdminAsync();
        var result = await onboarding.ListTenantMembersAsync(tenantId, actorId, isPlatformAdmin, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [HttpPost("/api/apps/tenants/{tenantId:guid}/members/invite")]
    public async Task<IActionResult> InviteTenantMember(Guid tenantId, [FromBody] InviteTenantUserRequest request, CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var isPlatformAdmin = await IsPlatformAppsAdminAsync();
        var result = await onboarding.InviteTenantMemberAsync(tenantId, request, actorId, isPlatformAdmin, cancellationToken);
        return ToResult(result, StatusCodes.Status201Created);
    }

    [HttpPost("/api/apps/tenants/{tenantId:guid}/members/{userId}/approve")]
    public async Task<IActionResult> ApproveTenantMember(
        Guid tenantId,
        string userId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ApproveTenantUserRequest? request,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var isPlatformAdmin = await IsPlatformAppsAdminAsync();
        var result = await onboarding.ApproveTenantMemberAsync(tenantId, userId, request, actorId, isPlatformAdmin, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [HttpPost("/api/apps/tenants/{tenantId:guid}/allocations")]
    public async Task<IActionResult> AllocateTenantUser(
        Guid tenantId,
        [FromBody] AllocateTenantUserApplicationRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var isPlatformAdmin = await IsPlatformAppsAdminAsync();
        var result = await onboarding.AllocateTenantUserAsync(tenantId, request, actorId, isPlatformAdmin, cancellationToken);
        return ToResult(result, StatusCodes.Status201Created);
    }

    private string? GetActorId() => User.FindFirst("sub")?.Value;

    private async Task<bool> IsPlatformAppsAdminAsync()
    {
        var auth = await authorizationService.AuthorizeAsync(User, null, "AppsAdminAccess");
        return auth.Succeeded;
    }

    private IActionResult ToResult<T>(OnboardingOperationResult<T> result, int successStatus)
    {
        if (result.ErrorCode == "UNAUTHORIZED")
            return Unauthorized(ErrorEnvelope(result.ErrorCode, result.ErrorMessage ?? "Authentication required."));
        if (result.ErrorCode is "FORBIDDEN" or "TENANT_ISOLATION_VIOLATION")
            return StatusCode(StatusCodes.Status403Forbidden, ErrorEnvelope(result.ErrorCode, result.ErrorMessage ?? "Forbidden."));
        if (result.ErrorCode is "SUBSCRIBER_NOT_FOUND" or "TENANT_NOT_FOUND" or "ACCESS_REQUEST_NOT_FOUND" or "USER_NOT_FOUND" or "MEMBER_NOT_FOUND" or "SUBSCRIPTION_NOT_FOUND" or "PACKAGE_NOT_FOUND")
            return NotFound(ErrorEnvelope(result.ErrorCode, result.ErrorMessage ?? "Resource not found."));
        if (result.ErrorCode is "DUPLICATE_SUBSCRIBER" or "DUPLICATE_TENANT" or "DUPLICATE_TENANT_CODE" or "DUPLICATE_APPLICATION_REQUEST" or "ALREADY_PROCESSED" or "SUBSCRIPTION_ALREADY_ACTIVE" or "MEMBER_ALREADY_EXISTS" or "USER_ALREADY_ALLOCATED" or "LICENSED_SEAT_LIMIT_EXCEEDED" or "PRICE_CHANGED")
            return Conflict(ErrorEnvelope(result.ErrorCode, result.ErrorMessage ?? "Request conflicts with existing state."));
        if (result.ErrorCode is not null)
            return BadRequest(ErrorEnvelope(result.ErrorCode, result.ErrorMessage ?? "Invalid onboarding request."));

        return StatusCode(successStatus, new { success = true, data = result.Data, error = (object?)null });
    }

    private static object ErrorEnvelope(string code, string message) => new
    {
        success = false,
        data = (object?)null,
        error = new { code, message }
    };
}
