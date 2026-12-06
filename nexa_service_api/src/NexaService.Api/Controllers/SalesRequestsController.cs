using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaService.Application.Features.Apps;

namespace NexaService.Api.Controllers;

[ApiController]
public sealed class SalesRequestsController : ControllerBase
{
    private readonly SalesRequestCommand salesRequests;
    private readonly SubscriberTenantOnboardingCommand onboarding;

    public SalesRequestsController(
        SalesRequestCommand salesRequests,
        SubscriberTenantOnboardingCommand onboarding)
    {
        this.salesRequests = salesRequests;
        this.onboarding = onboarding;
    }

    [AllowAnonymous]
    [HttpOptions("/api/v1/public/sales-requests")]
    [HttpOptions("/api/v1/public/sales-requests/revalidate")]
    public IActionResult PublicSalesRequestOptions()
    {
        SetPublicCorsHeaders();
        return NoContent();
    }

    [AllowAnonymous]
    [HttpPost("/api/v1/public/sales-requests/revalidate")]
    public async Task<IActionResult> RevalidatePublicPackage(
        [FromBody] RevalidateSubscriptionPackageRequest request,
        CancellationToken cancellationToken)
    {
        SetPublicCorsHeaders();
        var result = await onboarding.RevalidateSubscriptionPackageAsync(request, cancellationToken);
        return Ok(new { success = true, data = result, error = (object?)null });
    }

    [AllowAnonymous]
    [HttpPost("/api/v1/public/sales-requests")]
    public async Task<IActionResult> SubmitPublicRequest(
        [FromBody] SubmitPublicSalesRequestInput request,
        CancellationToken cancellationToken)
    {
        SetPublicCorsHeaders();
        var actorId = User.Identity?.IsAuthenticated == true ? User.FindFirst("sub")?.Value : null;
        var result = await salesRequests.SubmitPublicRequestAsync(request, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status201Created);
    }

    [Authorize]
    [HttpGet("/api/apps/sales-requests/customer-context")]
    public async Task<IActionResult> GetVerifiedCustomerContext(CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var context = await salesRequests.GetVerifiedCustomerContextAsync(actorId, cancellationToken);
        if (context is null)
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Active user session is required."));

        return Ok(new { success = true, data = context, error = (object?)null });
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpGet("/api/apps/sales-requests")]
    public async Task<IActionResult> ListSalesRequests(
        [FromQuery] string? q,
        [FromQuery] string? status,
        [FromQuery] string? relationship,
        [FromQuery] string? accountType,
        [FromQuery] string? applicationId,
        [FromQuery] string? assignedToUserId,
        [FromQuery] string? source,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await salesRequests.ListAsync(
            new SalesRequestListQuery(q, status, relationship, accountType, applicationId, assignedToUserId, source, page, pageSize),
            cancellationToken);

        return Ok(new { success = true, data = result, error = (object?)null });
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpGet("/api/apps/sales-requests/{id}")]
    public async Task<IActionResult> GetSalesRequestDetail(string id, CancellationToken cancellationToken)
    {
        var detail = await salesRequests.GetDetailAsync(id, cancellationToken);
        if (detail is null)
            return NotFound(ErrorEnvelope("SALES_REQUEST_NOT_FOUND", "Sales request not found."));

        return Ok(new { success = true, data = detail, error = (object?)null });
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPatch("/api/apps/sales-requests/{id}/assign")]
    public async Task<IActionResult> AssignSalesRequest(
        string id,
        [FromBody] AssignSalesRequestInput input,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await salesRequests.AssignAsync(id, input, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("/api/apps/sales-requests/{id}/notes")]
    public async Task<IActionResult> AddSalesRequestNote(
        string id,
        [FromBody] AddSalesRequestNoteInput input,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await salesRequests.AddNoteAsync(id, input, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("/api/apps/sales-requests/{id}/contact")]
    public async Task<IActionResult> RecordSalesRequestContact(
        string id,
        [FromBody] RecordSalesRequestContactInput input,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await salesRequests.RecordContactAsync(id, input, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("/api/apps/sales-requests/{id}/status")]
    public async Task<IActionResult> UpdateSalesRequestStatus(
        string id,
        [FromBody] UpdateSalesRequestStatusInput input,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await salesRequests.UpdateStatusAsync(id, input, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("/api/apps/sales-requests/{id}/link-customer")]
    public async Task<IActionResult> LinkSalesRequestCustomer(
        string id,
        [FromBody] LinkSalesRequestCustomerInput input,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await salesRequests.LinkCustomerAsync(id, input, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("/api/apps/sales-requests/{id}/create-onboarding")]
    public async Task<IActionResult> CreateOnboardingFromSalesRequest(
        string id,
        [FromBody] CreateOnboardingFromSalesRequestInput input,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await salesRequests.CreateOnboardingAsync(id, input, actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("/api/apps/sales-requests/{id}/convert")]
    public async Task<IActionResult> ConvertSalesRequest(
        string id,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ConvertSalesRequestInput? input,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(ErrorEnvelope("UNAUTHORIZED", "Authentication required."));

        var result = await salesRequests.ConvertAsync(id, input ?? new ConvertSalesRequestInput(null), actorId, cancellationToken);
        return ToResult(result, StatusCodes.Status200OK);
    }

    private void SetPublicCorsHeaders()
    {
        Response.Headers["Access-Control-Allow-Origin"] = "*";
        Response.Headers["Access-Control-Allow-Methods"] = "POST, OPTIONS";
        Response.Headers["Access-Control-Allow-Headers"] = "Content-Type, Authorization";
    }

    private IActionResult ToResult<T>(SalesRequestOperationResult<T> result, int successStatus)
    {
        if (result.ErrorCode == "UNAUTHORIZED")
            return Unauthorized(ErrorEnvelope(result.ErrorCode, result.ErrorMessage ?? "Authentication required."));
        if (result.ErrorCode is "FORBIDDEN" or "TENANT_ISOLATION_VIOLATION")
            return StatusCode(StatusCodes.Status403Forbidden, ErrorEnvelope(result.ErrorCode, result.ErrorMessage ?? "Forbidden."));
        if (result.ErrorCode is "SALES_REQUEST_NOT_FOUND" or "SUBSCRIBER_NOT_FOUND" or "TENANT_NOT_FOUND" or "USER_NOT_FOUND" or "PACKAGE_NOT_FOUND")
            return NotFound(ErrorEnvelope(result.ErrorCode, result.ErrorMessage ?? "Resource not found."));
        if (result.ErrorCode is "DUPLICATE_SALES_REQUEST" or "PRICE_CHANGED")
            return Conflict(ErrorEnvelope(result.ErrorCode, result.ErrorMessage ?? "Request conflict."));
        if (result.ErrorCode is not null)
            return BadRequest(ErrorEnvelope(result.ErrorCode, result.ErrorMessage ?? "Invalid sales request."));

        return StatusCode(successStatus, new { success = true, data = result.Data, error = (object?)null });
    }

    private static object ErrorEnvelope(string code, string message) => new
    {
        success = false,
        data = (object?)null,
        error = new { code, message }
    };
}
