using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaService.Application.Features.Apps;

namespace NexaService.Api.Controllers;

[ApiController]
[Route("api/apps")]
[Route("api/applications")]
[Authorize(Policy = "AppsAdminAccess")]
public sealed class AppsController : ControllerBase
{
    private readonly ApplicationRegistrationCommand registration;
    private readonly ApplicationManagementCommand management;
    private readonly ApplicationReleaseCommand releases;
    private readonly ApplicationFeatureCommand features;
    private readonly ApplicationSubscriptionCommand subscriptions;
    private readonly ApplicationAccessCommand access;
    private readonly PublicCatalogCommand publicCatalog;
    private readonly ApplicationServiceCommand catalogServices;

    public AppsController(ApplicationRegistrationCommand registration, ApplicationManagementCommand management, ApplicationReleaseCommand releases, ApplicationFeatureCommand features, ApplicationSubscriptionCommand subscriptions, ApplicationAccessCommand access, PublicCatalogCommand publicCatalog, ApplicationServiceCommand catalogServices)
    {
        this.registration = registration;
        this.management = management;
        this.releases = releases;
        this.features = features;
        this.subscriptions = subscriptions;
        this.access = access;
        this.publicCatalog = publicCatalog;
        this.catalogServices = catalogServices;
    }

    [HttpGet]
    public async Task<IActionResult> ListApplications([FromQuery] string? search, CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await management.ListApplicationsAsync(actorId, GetJwtRoles(), search, cancellationToken);
        if (result.ErrorCode == "FORBIDDEN")
            return StatusCode(StatusCodes.Status403Forbidden, new { success = false, data = (object?)null, error = new { code = "FORBIDDEN", message = result.ErrorMessage } });

        return Ok(result.Data);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetApplication(string id, CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await management.GetApplicationAsync(actorId, GetJwtRoles(), id, cancellationToken);
        return ToScopedResult(result);
    }

    [HttpPatch("{id}")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(object), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(object), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(object), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateApplication(
        string id,
        [FromBody] UpdateApplicationRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await management.UpdateApplicationAsync(actorId, GetJwtRoles(), id, request, cancellationToken);
        return ToScopedResult(result);
    }

    [HttpPost]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(object), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(object), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegisterApplication(
        [FromBody] RegisterApplicationRequest request,
        CancellationToken cancellationToken)
    {
        var creatorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(creatorId))
        {
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });
        }

        var result = await registration.ExecuteAsync(request, creatorId, cancellationToken);

        if (result.ErrorCode == "INVALID_NAME")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "INVALID_APPLICATION_NAME", message = "Application name is required and must not exceed 200 characters" } });
        if (result.ErrorCode == "OWNER_REQUIRED")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "APPLICATION_OWNER_REQUIRED", message = "Application owner user ID is required" } });
        if (result.ErrorCode is "INVALID_TYPE" or "INVALID_APPLICATION_TYPE")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "INVALID_APPLICATION_TYPE", message = "Application type is invalid or inactive" } });
        if (result.ErrorCode == "INVALID_LOOKUP_ID")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "INVALID_LOOKUP_ID", message = "One or more selected application lookup values are invalid" } });
        if (result.ErrorCode == "INVALID_DESCRIPTION")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "INVALID_DESCRIPTION", message = "Description must not exceed 4000 characters" } });
        if (result.ErrorCode == "INVALID_URL")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "INVALID_URL", message = "Application URL must be a valid http:// or https:// URL" } });
        if (result.ErrorCode == "INVALID_LOGO_URL")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "INVALID_LOGO_URL", message = "Logo URL must be a valid http:// or https:// URL (max 2048 characters)" } });
        if (result.ErrorCode == "INVALID_STATUS")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "INVALID_STATUS", message = "Initial application status must be DRAFT or ACTIVE" } });
        if (result.ErrorCode == "DUPLICATE_APPLICATION")
            return Conflict(new { success = false, data = (object?)null, error = new { code = "APPLICATION_ALREADY_EXISTS", message = "An application with this code already exists" } });
        if (result.ErrorCode is not null)
            return StatusCode(StatusCodes.Status500InternalServerError, new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Application could not be registered" } });

        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result.Application, error = (object?)null });
    }

    [HttpGet("/api/apps/{applicationId}/releases")]
    [HttpGet("/api/applications/{id}/releases")]
    public async Task<IActionResult> ListReleases(string? applicationId, string? id, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        if (string.IsNullOrWhiteSpace(resolvedId))
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "APPLICATION_ID_REQUIRED", message = "Application ID is required" } });

        var rows = await releases.ListAsync(resolvedId, cancellationToken);
        return Ok(new { success = true, data = rows, error = (object?)null });
    }

    [HttpPost("/api/apps/{applicationId}/releases")]
    [HttpPost("/api/applications/{id}/releases")]
    public async Task<IActionResult> CreateRelease(string? applicationId, string? id, [FromBody] RegisterReleaseRequest request, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        var creatorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(creatorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await releases.CreateAsync(resolvedId ?? string.Empty, request, creatorId, cancellationToken);
        if (result.ErrorCode == "INVALID_VERSION")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "INVALID_VERSION", message = "Version must use semantic major.minor.patch format" } });
        if (result.ErrorCode == "APPLICATION_NOT_FOUND")
            return NotFound(new { success = false, data = (object?)null, error = new { code = "APPLICATION_NOT_FOUND", message = "Application not found" } });
        if (result.ErrorCode == "RELEASE_ALREADY_EXISTS")
            return Conflict(new { success = false, data = (object?)null, error = new { code = "RELEASE_ALREADY_EXISTS", message = "Release version already exists for this application" } });
        if (result.ErrorCode is not null)
            return StatusCode(StatusCodes.Status500InternalServerError, new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Release could not be created" } });

        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result.Release, error = (object?)null });
    }

    [HttpPatch("/api/apps/{applicationId}/releases/{releaseId}")]
    [HttpPatch("/api/applications/{id}/releases/{releaseId}")]
    public async Task<IActionResult> UpdateRelease(string? applicationId, string? id, string releaseId, [FromBody] UpdateReleaseRequest request, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        var result = await releases.UpdateAsync(resolvedId ?? string.Empty, releaseId, request, cancellationToken);
        if (result.ErrorCode == "RELEASE_NOT_FOUND")
            return NotFound(new { success = false, data = (object?)null, error = new { code = "RELEASE_NOT_FOUND", message = "Release not found" } });
        if (result.ErrorCode == "INVALID_STATUS")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "INVALID_STATUS", message = "Release status is invalid" } });

        return Ok(new { success = true, data = result.Release, error = (object?)null });
    }

    [HttpPost("/api/apps/{applicationId}/releases/{releaseId}/publish")]
    [HttpPost("/api/applications/{id}/releases/{releaseId}/publish")]
    public async Task<IActionResult> PublishRelease(string? applicationId, string? id, string releaseId, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        var editorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(editorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await releases.PublishAsync(resolvedId ?? string.Empty, releaseId, editorId, cancellationToken);
        if (result.ErrorCode == "RELEASE_NOT_FOUND")
            return NotFound(new { success = false, data = (object?)null, error = new { code = "RELEASE_NOT_FOUND", message = "Release not found" } });
        if (result.ErrorCode == "RELEASE_ALREADY_PUBLISHED")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "RELEASE_ALREADY_PUBLISHED", message = "Release is already published" } });

        return Ok(new { success = true, data = result.Release, error = (object?)null });
    }

    [HttpPost("/api/apps/{applicationId}/releases/{releaseId}/rollback")]
    [HttpPost("/api/applications/{id}/releases/{releaseId}/rollback")]
    public async Task<IActionResult> RollbackRelease(string? applicationId, string? id, string releaseId, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        var editorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(editorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await releases.RollbackAsync(resolvedId ?? string.Empty, releaseId, editorId, cancellationToken);
        if (result.ErrorCode == "RELEASE_NOT_FOUND")
            return NotFound(new { success = false, data = (object?)null, error = new { code = "RELEASE_NOT_FOUND", message = "Release not found" } });
        if (result.ErrorCode == "RELEASE_ALREADY_ROLLBACKED")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "RELEASE_ALREADY_ROLLBACKED", message = "Release is already rolled back" } });

        return Ok(new { success = true, data = new { release = result.Release }, error = (object?)null });
    }

    [HttpGet("/api/apps/{applicationId}/features")]
    [HttpGet("/api/applications/{id}/features")]
    [HttpGet("/api/v1/admin/applications/{applicationId}/features")]
    public async Task<IActionResult> ListFeatures(string? applicationId, string? id, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        if (string.IsNullOrWhiteSpace(resolvedId))
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "APPLICATION_ID_REQUIRED", message = "Application ID is required" } });

        var featureRows = await features.ListFeaturesAsync(resolvedId, cancellationToken);
        var categoryRows = await features.ListCategoriesAsync(resolvedId, cancellationToken);
        return Ok(new { success = true, data = new { features = featureRows, categories = categoryRows }, error = (object?)null });
    }

    [HttpGet("/api/apps/{applicationId}/features/suggestions")]
    [HttpGet("/api/applications/{id}/features/suggestions")]
    public async Task<IActionResult> ListFeatureSuggestions(string? applicationId, string? id, [FromQuery] string? featureType, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        if (string.IsNullOrWhiteSpace(resolvedId))
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "APPLICATION_ID_REQUIRED", message = "Application ID is required" } });

        var suggestions = await features.ListSuggestionsByTypeAsync(featureType, cancellationToken);
        return Ok(new { success = true, data = suggestions, error = (object?)null });
    }

    [HttpPost("/api/apps/{applicationId}/features")]
    [HttpPost("/api/applications/{id}/features")]
    [HttpPost("/api/v1/admin/applications/{applicationId}/features")]
    public async Task<IActionResult> CreateFeature(string? applicationId, string? id, [FromBody] CreateApplicationFeatureRequest request, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await features.CreateFeatureAsync(resolvedId ?? string.Empty, request, actorId, cancellationToken);
        if (result.ErrorCode is "APPLICATION_NOT_FOUND" or "CATEGORY_NOT_FOUND" or "PARENT_FEATURE_NOT_FOUND")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Feature references an invalid application, category or parent" } });
        if (result.ErrorCode is "INVALID_FEATURE_CODE" or "INVALID_FEATURE_NAME" or "INVALID_FEATURE_TYPE" or "INVALID_STATUS" or "INVALID_DISPLAY_ORDER")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Feature fields are invalid" } });
        if (result.ErrorCode == "FEATURE_ALREADY_EXISTS")
            return Conflict(new { success = false, data = (object?)null, error = new { code = "FEATURE_ALREADY_EXISTS", message = "Feature code already exists for this application" } });

        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result.Feature, error = (object?)null });
    }

    [HttpGet("/api/apps/{applicationId}/features/{featureId}")]
    [HttpGet("/api/applications/{id}/features/{featureId}")]
    public async Task<IActionResult> GetFeature(string? applicationId, string? id, string featureId, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        if (string.IsNullOrWhiteSpace(resolvedId))
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "APPLICATION_ID_REQUIRED", message = "Application ID is required" } });

        var feature = await features.GetFeatureAsync(resolvedId, featureId, cancellationToken);
        return feature is null
            ? NotFound(new { success = false, data = (object?)null, error = new { code = "FEATURE_NOT_FOUND", message = "Feature not found" } })
            : Ok(new { success = true, data = feature, error = (object?)null });
    }

    [HttpPut("/api/apps/{applicationId}/features/{featureId}")]
    [HttpPut("/api/applications/{id}/features/{featureId}")]
    public async Task<IActionResult> UpdateFeature(string? applicationId, string? id, string featureId, [FromBody] UpdateApplicationFeatureRequest request, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await features.UpdateFeatureAsync(resolvedId ?? string.Empty, featureId, request, actorId, cancellationToken);
        if (result.ErrorCode == "FEATURE_NOT_FOUND")
            return NotFound(new { success = false, data = (object?)null, error = new { code = "FEATURE_NOT_FOUND", message = "Feature not found" } });
        if (result.ErrorCode is "INVALID_FEATURE_NAME" or "INVALID_FEATURE_TYPE" or "INVALID_STATUS" or "INVALID_DISPLAY_ORDER" or "INVALID_PARENT_FEATURE" or "CATEGORY_NOT_FOUND")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Feature update is invalid" } });

        return Ok(new { success = true, data = result.Feature, error = (object?)null });
    }

    [HttpDelete("/api/apps/{applicationId}/features/{featureId}")]
    [HttpDelete("/api/applications/{id}/features/{featureId}")]
    public async Task<IActionResult> RetireFeature(string? applicationId, string? id, string featureId, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var retired = await features.RetireFeatureAsync(resolvedId ?? string.Empty, featureId, actorId, cancellationToken);
        return retired.ErrorCode == "FEATURE_NOT_FOUND"
            ? NotFound(new { success = false, data = (object?)null, error = new { code = "FEATURE_NOT_FOUND", message = "Feature not found" } })
            : Ok(new { success = true, data = new { success = true, message = "Feature retired successfully", feature = retired.Feature }, error = (object?)null });
    }

    [HttpPost("/api/apps/{applicationId}/features/categories")]
    [HttpPost("/api/applications/{id}/features/categories")]
    [HttpPost("/api/v1/admin/applications/{applicationId}/features/categories")]
    public async Task<IActionResult> CreateFeatureCategory(string? applicationId, string? id, [FromBody] FeatureCategoryRequest request, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await features.CreateCategoryAsync(resolvedId ?? string.Empty, request, actorId, cancellationToken);
        if (result.ErrorCode is "INVALID_CATEGORY_CODE" or "INVALID_CATEGORY_NAME" or "INVALID_DISPLAY_ORDER")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Feature category fields are invalid" } });
        if (result.ErrorCode == "APPLICATION_NOT_FOUND")
            return NotFound(new { success = false, data = (object?)null, error = new { code = "APPLICATION_NOT_FOUND", message = "Application not found" } });

        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result.Category, error = (object?)null });
    }

    [HttpGet("/api/apps/subscriptions")]
    [HttpGet("/api/v1/subscriptions")]
    public async Task<IActionResult> ListSubscriptions([FromQuery] string? applicationId, [FromQuery] string? tenantId, CancellationToken cancellationToken)
    {
        var rows = await subscriptions.ListAsync(applicationId, tenantId, cancellationToken);
        return Ok(new { success = true, data = rows, error = (object?)null });
    }

    [HttpPost("/api/apps/subscriptions")]
    [HttpPost("/api/v1/subscriptions")]
    public async Task<IActionResult> CreateSubscription([FromBody] CreateApplicationSubscriptionRequest request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await subscriptions.CreateAsync(request, actorId, cancellationToken);
        if (result.ErrorCode is "INVALID_APPLICATION_ID" or "INVALID_TENANT_ID" or "PACKAGE_REQUIRED" or "SUBSCRIPTION_START_REQUIRED" or "INVALID_SUBSCRIPTION_PERIOD" or "INVALID_LICENSED_USER_LIMIT" or "INVALID_STATUS")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Subscription fields are invalid" } });
        if (result.ErrorCode is "APPLICATION_NOT_FOUND" or "PACKAGE_NOT_FOUND")
            return NotFound(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Application or package not found" } });
        if (result.ErrorCode == "SUBSCRIPTION_ALREADY_EXISTS")
            return Conflict(new { success = false, data = (object?)null, error = new { code = "SUBSCRIPTION_ALREADY_EXISTS", message = "Tenant already has a subscription for this application" } });

        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result.Subscription, error = (object?)null });
    }

    [HttpGet("/api/apps/{applicationId}/allocations")]
    public async Task<IActionResult> ListAllocations(string applicationId, CancellationToken cancellationToken)
    {
        var rows = await subscriptions.ListAllocationsAsync(applicationId, cancellationToken);
        return Ok(new { success = true, data = rows, error = (object?)null });
    }

    [HttpPost("/api/apps/{applicationId}/allocations")]
    public async Task<IActionResult> CreateAllocation(string applicationId, [FromBody] CreateApplicationAllocationRequest request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var effectiveRequest = request with { ApplicationId = applicationId };
        var result = await subscriptions.CreateAllocationAsync(effectiveRequest, actorId, cancellationToken);
        if (result.ErrorCode is "INVALID_APPLICATION_ID" or "SUBSCRIPTION_REQUIRED" or "INVALID_TENANT_ID" or "INVALID_USER_ID" or "ALLOCATION_START_REQUIRED" or "INVALID_ALLOCATION_PERIOD")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Allocation fields are invalid" } });
        if (result.ErrorCode is "SUBSCRIPTION_NOT_FOUND" or "SUBSCRIPTION_CONTEXT_MISMATCH")
            return NotFound(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Subscription context not found" } });
        if (result.ErrorCode is "SUBSCRIPTION_NOT_ACTIVE" or "LICENSED_SEAT_LIMIT_EXCEEDED" or "USER_ALREADY_ALLOCATED")
            return Conflict(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Allocation could not be approved" } });

        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result.Allocation, error = (object?)null });
    }

    [HttpPost("/api/apps/allocations/{allocationId}/revoke")]
    public async Task<IActionResult> RevokeAllocation(string allocationId, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await subscriptions.RevokeAllocationAsync(allocationId, actorId, cancellationToken);
        if (result.ErrorCode == "ALLOCATION_NOT_FOUND")
            return NotFound(new { success = false, data = (object?)null, error = new { code = "ALLOCATION_NOT_FOUND", message = "Allocation not found" } });
        if (result.ErrorCode == "ALLOCATION_ALREADY_REVOKED")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = "ALLOCATION_ALREADY_REVOKED", message = "Allocation is already revoked" } });

        return Ok(new { success = true, data = result.Allocation, error = (object?)null });
    }

    [HttpGet("/api/apps/access-requests")]
    [HttpGet("/api/v1/access-requests")]
    public async Task<IActionResult> ListAccessRequests([FromQuery] string? status, CancellationToken cancellationToken)
    {
        var rows = await access.ListAsync(status, cancellationToken);
        return Ok(new { success = true, data = rows, error = (object?)null });
    }

    [HttpPost("/api/apps/access-requests/{requestId}/approve")]
    [HttpPost("/api/v1/access-requests/{requestId}/approve")]
    public async Task<IActionResult> ApproveAccessRequest(string requestId, CancellationToken cancellationToken)
    {
        var operatorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(operatorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await access.ApproveAsync(requestId, operatorId, cancellationToken);
        if (result.ErrorCode is "ACCESS_REQUEST_NOT_FOUND" or "ACCESS_REQUEST_RESOLVED")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Access request is invalid or already resolved" } });
        if (result.ErrorCode is "ACTIVE_SUBSCRIPTION_REQUIRED" or "LICENSED_SEAT_LIMIT_EXCEEDED")
            return Conflict(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Request cannot be approved" } });

        return Ok(new { success = true, data = result.Request, message = "User allocation generated and access request approved.", error = (object?)null });
    }

    [HttpPost("/api/apps/access-requests/{requestId}/reject")]
    [HttpPost("/api/v1/access-requests/{requestId}/reject")]
    public async Task<IActionResult> RejectAccessRequest(string requestId, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] RejectAccessRequestRequest? body, CancellationToken cancellationToken)
    {
        var operatorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(operatorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await access.RejectAsync(requestId, operatorId, body?.ReviewNotes, cancellationToken);
        if (result.ErrorCode is "ACCESS_REQUEST_NOT_FOUND" or "ACCESS_REQUEST_RESOLVED")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Access request is invalid or already resolved" } });

        return Ok(new { success = true, data = result.Request, message = "Access request rejected.", error = (object?)null });
    }

    [AllowAnonymous]
    [HttpPost("/api/apps/access/validate")]
    [HttpPost("/api/v1/access/validate")]
    public async Task<IActionResult> ValidateAccess([FromBody] ValidateAccessRequest request, CancellationToken cancellationToken)
    {
        var bearerHeader = Request.Headers.Authorization.ToString();
        var internalToken = Request.Headers["X-Internal-Token"].ToString();
        if (string.IsNullOrWhiteSpace(bearerHeader) && string.IsNullOrWhiteSpace(internalToken))
            return Unauthorized(new { allowed = false, reasonCode = "UNAUTHORIZED_CALLER", message = "Authentication token is required." });

        if (!string.IsNullOrWhiteSpace(bearerHeader) && User.Identity?.IsAuthenticated != true)
            return Unauthorized(new { allowed = false, reasonCode = "UNAUTHORIZED_CALLER", message = "Authentication token is invalid." });

        if (!string.IsNullOrWhiteSpace(internalToken))
        {
            var configuredToken = Environment.GetEnvironmentVariable("NEXA_INTERNAL_API_TOKEN") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(configuredToken) || !string.Equals(internalToken, configuredToken, StringComparison.Ordinal))
                return Unauthorized(new { allowed = false, reasonCode = "UNAUTHORIZED_CALLER", message = "Internal API token is invalid." });
        }

        var result = await access.ValidateAccessAsync(request.UserId, request.ApplicationCode, request.TenantId, cancellationToken);
        var response = new
        {
            allowed = result.Allowed,
            reasonCode = result.ReasonCode,
            message = result.Message,
            applicationCode = result.ApplicationCode,
            role = result.Role,
            permissions = result.Permissions,
            accessExpiresAt = result.AccessExpiresAt?.ToUniversalTime().ToString("O")
        };
        if (!result.Allowed)
            return StatusCode(StatusCodes.Status403Forbidden, response);
        return Ok(response);
    }

    [AllowAnonymous]
    [HttpPost("/api/apps/entitlements/check")]
    [HttpPost("/api/v1/entitlements/check")]
    public async Task<IActionResult> CheckEntitlement([FromBody] EntitlementCheckRequest request, CancellationToken cancellationToken)
    {
        var result = await access.CheckEntitlementAsync(request, cancellationToken);
        var response = new
        {
            allowed = result.Allowed,
            featureCode = result.FeatureCode,
            featureName = result.FeatureName,
            featureType = result.FeatureType,
            limit = result.Limit,
            used = result.Used,
            remaining = result.Remaining,
            unit = result.Unit,
            displayValue = result.DisplayValue,
            reasonCode = result.ReasonCode,
            message = result.Message
        };

        if (result.ReasonCode is "APP_NOT_FOUND" or "FEATURE_NOT_FOUND")
            return NotFound(response);
        if (!result.Allowed)
            return StatusCode(StatusCodes.Status403Forbidden, response);
        return Ok(response);
    }

    [AllowAnonymous]
    [HttpOptions("/api/v1/public/applications")]
    [HttpOptions("/api/v1/public/applications/{applicationId}")]
    [HttpOptions("/api/v1/public/applications/{applicationId}/pricing")]
    [HttpOptions("/api/v1/public/applications/{applicationId}/pricing-matrix")]
    public IActionResult PublicCatalogOptions()
    {
        SetPublicCorsHeaders();
        return StatusCode(StatusCodes.Status204NoContent);
    }

    [AllowAnonymous]
    [HttpGet("/api/v1/public/applications")]
    [HttpGet("/api/apps/public/catalog")]
    public async Task<IActionResult> GetPublicCatalog(CancellationToken cancellationToken)
    {
        SetPublicCorsHeaders();
        var search = Request.Query["search"].ToString();
        var category = Request.Query["category"].ToString();
        var productType = Request.Query["type"].ToString();
        var sort = Request.Query["sort"].ToString();

        var page = int.TryParse(Request.Query["page"], out var parsedPage) ? parsedPage : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var parsedPageSize) ? parsedPageSize : 9;

        var result = await publicCatalog.GetCatalogAsync(new PublicCatalogQuery(
            string.IsNullOrWhiteSpace(search) ? null : search,
            string.IsNullOrWhiteSpace(category) ? null : category,
            string.IsNullOrWhiteSpace(productType) ? null : productType,
            string.IsNullOrWhiteSpace(sort) ? "name" : sort,
            page,
            pageSize), cancellationToken);

        var products = result.Products.Select(value => new
        {
            id = value.Id,
            code = value.Code,
            name = value.Name,
            logo = value.Logo,
            description = value.Description,
            category = value.Category,
            productType = value.ProductType,
            publicVersion = value.PublicVersion,
            releaseDate = value.ReleaseDate,
            pricingPublished = value.PricingPublished,
            startingPrice = value.StartingPrice,
            currency = value.Currency
        });

        return Ok(new
        {
            products,
            categories = result.Categories,
            productTypes = result.ProductTypes,
            pagination = new { page = result.Page, pageSize = result.PageSize, total = result.Total, totalPages = result.TotalPages }
        });
    }

    [AllowAnonymous]
    [HttpGet("/api/v1/public/applications/{applicationId}")]
    [HttpGet("/api/apps/public/catalog/{applicationId}")]
    public async Task<IActionResult> GetPublicApplication(string applicationId, CancellationToken cancellationToken)
    {
        SetPublicCorsHeaders();
        var application = await publicCatalog.GetApplicationAsync(applicationId, cancellationToken);
        if (application is null)
            return NotFound(new { error = "Application not found." });

        return Ok(new
        {
            application = new
            {
                id = application.Id,
                code = application.Code,
                name = application.Name,
                logo = application.Logo,
                description = application.Description,
                overview = application.Overview,
                category = application.Category,
                productType = application.ProductType,
                currentVersion = application.CurrentVersion,
                releaseDate = application.ReleaseDate,
                releaseNotes = application.ReleaseNotes,
                screenshots = application.Screenshots,
                documentationLinks = application.DocumentationLinks,
                allowSelfSubscribe = application.AllowSelfSubscribe,
                hasPublishedPricing = application.HasPublishedPricing
            },
            features = application.Features,
            services = application.Services,
            bundledApplications = application.BundledApplications
        });
    }

    [AllowAnonymous]
    [HttpGet("/api/v1/public/applications/{applicationId}/pricing")]
    [HttpGet("/api/apps/public/catalog/{applicationId}/pricing")]
    public async Task<IActionResult> GetPublicPricing(string applicationId, CancellationToken cancellationToken)
    {
        SetPublicCorsHeaders();
        var result = await publicCatalog.GetPricingAsync(applicationId, cancellationToken);
        if (result is null)
            return NotFound(new { error = "Published pricing is unavailable." });

        return Ok(new
        {
            application = result.Application,
            publication = result.Publication,
            tiers = result.Tiers,
            packages = result.Packages,
            features = result.Features
        });
    }

    [AllowAnonymous]
    [HttpGet("/api/v1/public/applications/{applicationId}/pricing-matrix")]
    [HttpGet("/api/apps/public/catalog/{applicationId}/pricing-matrix")]
    public async Task<IActionResult> GetPublicPricingMatrix(string applicationId, CancellationToken cancellationToken)
    {
        SetPublicCorsHeaders();
        var result = await publicCatalog.GetPackageMatrixAsync(applicationId, cancellationToken);
        if (result is null)
            return NotFound(new { error = "Published pricing is unavailable." });

        return Ok(new
        {
            applicationId = result.ApplicationId,
            applicationName = result.ApplicationName,
            publishedVersion = result.PublishedVersion,
            publishedAt = result.PublishedAt,
            columns = result.Columns,
            rows = result.Rows,
            tiers = result.Tiers
        });
    }

    private void SetPublicCorsHeaders()
    {
        Response.Headers["Access-Control-Allow-Origin"] = "*";
        Response.Headers["Access-Control-Allow-Methods"] = "GET, OPTIONS";
        Response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
    }

    [HttpGet("/api/apps/services")]
    [HttpGet("/api/v1/services")]
    public async Task<IActionResult> ListCatalogServices([FromQuery] string? applicationId, CancellationToken cancellationToken)
    {
        var rows = await catalogServices.ListServicesAsync(applicationId, cancellationToken);
        return Ok(new { success = true, data = rows, error = (object?)null });
    }

    [HttpPost("/api/apps/services")]
    [HttpPost("/api/v1/services")]
    public async Task<IActionResult> CreateCatalogService([FromBody] CatalogServiceRequest request, CancellationToken cancellationToken)
    {
        var result = await catalogServices.CreateServiceAsync(request, cancellationToken);
        if (result.ErrorCode is "INVALID_SERVICE_CODE" or "INVALID_SERVICE_NAME" or "INVALID_BASE_PRICE" or "INVALID_APPLICATION_ID")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Catalog service fields are invalid" } });
        if (result.ErrorCode is "APPLICATION_NOT_FOUND" or "SERVICE_NOT_FOUND")
            return NotFound(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Catalog service reference not found" } });
        if (result.ErrorCode == "SERVICE_ALREADY_EXISTS")
            return Conflict(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Catalog service already exists" } });

        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result.Service, error = (object?)null });
    }

    [HttpGet("/api/apps/packages/{packageId}/items")]
    [HttpGet("/api/v1/packages/{packageId}/items")]
    public async Task<IActionResult> ListPackageBundles(string packageId, CancellationToken cancellationToken)
    {
        var rows = await catalogServices.ListBundlesAsync(packageId, cancellationToken);
        return Ok(new { success = true, data = rows, error = (object?)null });
    }

    [HttpPost("/api/apps/packages/{packageId}/items")]
    [HttpPost("/api/v1/packages/{packageId}/items")]
    public async Task<IActionResult> CreatePackageBundle(string packageId, [FromBody] PackageBundleRequest request, CancellationToken cancellationToken)
    {
        var effectiveRequest = request with { PackageId = packageId };
        var result = await catalogServices.CreateBundleAsync(effectiveRequest, cancellationToken);
        if (result.ErrorCode is "PACKAGE_REQUIRED" or "INVALID_ITEM_TYPE" or "SERVICE_REQUIRED")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Package bundle fields are invalid" } });
        if (result.ErrorCode is "PACKAGE_NOT_FOUND" or "FEATURE_NOT_FOUND" or "BUNDLED_APPLICATION_NOT_FOUND" or "SERVICE_NOT_FOUND" or "PARENT_ITEM_NOT_FOUND")
            return NotFound(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Package bundle reference not found" } });

        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result.Bundle, error = (object?)null });
    }

    [HttpGet("/api/apps/orders")]
    [HttpGet("/api/v1/orders")]
    public async Task<IActionResult> ListServiceOrders([FromQuery] string? tenantId, [FromQuery] string? subscriptionId, CancellationToken cancellationToken)
    {
        var rows = await catalogServices.ListOrdersAsync(tenantId, subscriptionId, cancellationToken);
        return Ok(new { success = true, data = rows, error = (object?)null });
    }

    [HttpPost("/api/apps/orders")]
    [HttpPost("/api/v1/orders")]
    public async Task<IActionResult> CreateServiceOrder([FromBody] CreateServiceOrderRequest request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await catalogServices.CreateOrderAsync(request, actorId, cancellationToken);
        if (result.ErrorCode is "INVALID_TENANT_ID" or "INVALID_QUANTITY" or "INVALID_UNIT_PRICE" or "INVALID_STATUS")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Service order fields are invalid" } });
        if (result.ErrorCode is "SERVICE_NOT_FOUND" or "SUBSCRIPTION_CONTEXT_MISMATCH")
            return NotFound(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Service order reference not found" } });

        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result.Order, error = (object?)null });
    }

    [HttpPost("/api/apps/orders/{orderId}/fulfillment")]
    [HttpPost("/api/v1/orders/{orderId}/fulfillment")]
    public async Task<IActionResult> AddServiceFulfillment(Guid orderId, [FromBody] UpdateServiceFulfillmentRequest request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await catalogServices.AddFulfillmentAsync(orderId, request.Status, request.Notes, actorId, cancellationToken);
        if (result.ErrorCode is "ORDER_NOT_FOUND")
            return NotFound(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Service order not found" } });
        if (result.ErrorCode is "INVALID_FULFILLMENT_STATUS")
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = "Fulfillment status is invalid" } });

        return Ok(new { success = true, data = result.Fulfillment, order = result.Order, error = (object?)null });
    }

    [HttpGet("/api/apps/subscriptions/{subscriptionId}/items")]
    [HttpGet("/api/v1/subscriptions/{subscriptionId}/items")]
    public async Task<IActionResult> ListSubscriptionItems(string subscriptionId, CancellationToken cancellationToken)
    {
        var rows = await catalogServices.ListSubscriptionItemsAsync(subscriptionId, cancellationToken);
        return Ok(new { success = true, data = rows, error = (object?)null });
    }

    [HttpGet("/api/apps/{applicationId}/users")]
    [HttpGet("/api/applications/{id}/users")]
    public async Task<IActionResult> ListApplicationUsers(string? applicationId, string? id, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? id;
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await management.ListScopedUsersAsync(actorId, GetJwtRoles(), resolvedId ?? string.Empty, cancellationToken);
        return ToScopedResult(result);
    }

    [HttpGet("/api/apps/{applicationId}/users/eligible")]
    [HttpGet("/api/applications/{id}/users/eligible")]
    public async Task<IActionResult> SearchEligibleApplicationUsers(
        string? applicationId,
        string? id,
        [FromQuery] string? query,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var resolvedId = applicationId ?? id;
        var actorId = GetActorId();
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = "UNAUTHORIZED", message = "Authentication required" } });

        var result = await management.SearchEligibleUsersAsync(
            actorId,
            GetJwtRoles(),
            resolvedId ?? string.Empty,
            query,
            page,
            pageSize,
            cancellationToken);
        return ToScopedResult(result);
    }

    private string? GetActorId() => User.FindFirst("sub")?.Value;

    private IReadOnlyCollection<string> GetJwtRoles() =>
        User.FindAll("roles")
            .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    private IActionResult ToScopedResult<T>(ApplicationOperationResult<T> result)
    {
        if (result.ErrorCode == "UNAUTHORIZED")
            return Unauthorized(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Authentication required" } });

        if (result.ErrorCode is "FORBIDDEN" or "UNAUTHORIZED_APPLICATION_USER_SELECTION" or "UNAUTHORIZED_OWNER_SELECTION")
            return StatusCode(StatusCodes.Status403Forbidden, new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Forbidden" } });

        if (result.ErrorCode == "APPLICATION_NOT_FOUND")
            return NotFound(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Application not found" } });

        if (result.ErrorCode is not null)
            return BadRequest(new { success = false, data = (object?)null, error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Invalid application request" } });

        return Ok(new { success = true, data = result.Data, error = (object?)null });
    }
}
