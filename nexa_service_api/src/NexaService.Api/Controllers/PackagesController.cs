using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaService.Application.Features.Apps;

namespace NexaService.Api.Controllers;

[ApiController]
[Authorize(Policy = "AppsAdminAccess")]
public sealed class PackagesController : ControllerBase
{
    private readonly ApplicationPackageCommand packages;

    public PackagesController(ApplicationPackageCommand packages)
    {
        this.packages = packages;
    }

    [HttpGet("/api/v1/packages")]
    [HttpGet("/api/apps/{applicationId}/packages")]
    public async Task<IActionResult> ListPackages(string? applicationId, [FromQuery(Name = "applicationId")] string? queryApplicationId, CancellationToken cancellationToken)
    {
        var resolvedId = applicationId ?? queryApplicationId;
        if (string.IsNullOrWhiteSpace(resolvedId))
            return BadRequest(new { error = new { code = "INVALID_APPLICATION_ID", message = "Application ID is required." } });

        var rows = await packages.ListByApplicationAsync(resolvedId, cancellationToken);
        return Ok(rows);
    }

    [HttpGet("/api/v1/packages/{packageId}")]
    public async Task<IActionResult> GetPackage(string packageId, CancellationToken cancellationToken)
    {
        var package = await packages.GetByIdAsync(packageId, cancellationToken);
        return package is null
            ? NotFound(new { error = new { code = "PACKAGE_NOT_FOUND", message = "Package not found." } })
            : Ok(package);
    }

    [HttpPost("/api/v1/packages")]
    [HttpPost("/api/apps/{applicationId}/packages")]
    public async Task<IActionResult> CreatePackage(string? applicationId, [FromBody] CreateApplicationPackageRequest request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { error = new { code = "UNAUTHORIZED", message = "Authentication required." } });

        var effectiveRequest = string.IsNullOrWhiteSpace(applicationId)
            ? request
            : request with { ApplicationId = applicationId };

        var result = await packages.CreateAsync(effectiveRequest, actorId, cancellationToken);
        if (result.ErrorCode == "UNAUTHORIZED")
            return Unauthorized(new { error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Authentication required." } });
        if (result.ErrorCode == "APPLICATION_NOT_FOUND")
            return NotFound(new { error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Application not found." } });
        if (result.ErrorCode == "PACKAGE_CODE_CONFLICT")
            return Conflict(new { error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Package code conflict." } });
        if (result.ErrorCode is not null)
            return BadRequest(new { error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Package fields are invalid." } });

        return StatusCode(StatusCodes.Status201Created, result.Package);
    }

    [HttpPut("/api/v1/packages/{packageId}")]
    public async Task<IActionResult> UpdatePackage(string packageId, [FromBody] UpdateApplicationPackageRequest request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { error = new { code = "UNAUTHORIZED", message = "Authentication required." } });

        var result = await packages.UpdateAsync(packageId, request, actorId, cancellationToken);
        if (result.ErrorCode == "UNAUTHORIZED")
            return Unauthorized(new { error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Authentication required." } });
        if (result.ErrorCode == "PACKAGE_NOT_FOUND")
            return NotFound(new { error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Package not found." } });
        if (result.ErrorCode is not null)
            return BadRequest(new { error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Package update is invalid." } });

        return Ok(result.Package);
    }

    [HttpDelete("/api/v1/packages/{packageId}")]
    public async Task<IActionResult> DeletePackage(string packageId, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { error = new { code = "UNAUTHORIZED", message = "Authentication required." } });

        var deleted = await packages.DeleteAsync(packageId, actorId, cancellationToken);
        return deleted
            ? Ok(new { success = true })
            : NotFound(new { error = new { code = "PACKAGE_NOT_FOUND", message = "Package not found." } });
    }

    [HttpPost("/api/v1/applications/{applicationId}/publish-packages")]
    public async Task<IActionResult> PublishPackages(
        string applicationId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] PublishPackagesRequest? body,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId))
            return Unauthorized(new { error = new { code = "UNAUTHORIZED", message = "Authentication required." } });

        var result = await packages.PublishSnapshotAsync(applicationId, body?.ChangeNote, actorId, cancellationToken);
        if (result.ErrorCode == "APPLICATION_NOT_FOUND")
            return NotFound(new { error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Application not found." } });
        if (result.ErrorCode is not null)
            return BadRequest(new { error = new { code = result.ErrorCode, message = result.ErrorMessage ?? "Unable to publish packages." } });

        return Ok(new
        {
            success = true,
            id = result.PublicationId,
            version = result.Version,
            publishedAt = result.PublishedAt
        });
    }
}
