using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaService.Application.Features.Auth.Commands;
using NexaService.Application.Features.Auth.DTOs;

namespace NexaService.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/auth/lookups")]
public sealed class AuthLookupsController(LookupQuery lookups) : ControllerBase
{
    [HttpGet("{categoryCode}")]
    public async Task<IActionResult> GetCategory(string categoryCode, CancellationToken cancellationToken)
    {
        var category = await lookups.GetActiveCategoryAsync(categoryCode, cancellationToken);
        return category is null
            ? NotFound(new { success = false, data = (object?)null, error = new { code = "LOOKUP_CATEGORY_NOT_FOUND", message = "Lookup category was not found or is inactive." } })
            : Ok(new { success = true, data = category, error = (object?)null });
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpGet("{categoryCode}/manage")]
    public async Task<IActionResult> GetManagedCategory(string categoryCode, CancellationToken cancellationToken)
    {
        var category = await lookups.GetManagedCategoryAsync(categoryCode, cancellationToken);
        return category is null
            ? NotFound(new { success = false, error = new { code = "LOOKUP_CATEGORY_NOT_FOUND", message = "Lookup category was not found." } })
            : Ok(new { success = true, data = category });
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPost("{categoryCode}/values")]
    public async Task<IActionResult> CreateValue(string categoryCode, [FromBody] CreateLookupValueRequest request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId)) return Unauthorized();
        return WriteResponse(await lookups.CreateValueAsync(categoryCode, request, actorId, cancellationToken), true);
    }

    [Authorize(Policy = "AppsAdminAccess")]
    [HttpPatch("{categoryCode}/values/{id:guid}")]
    public async Task<IActionResult> UpdateValue(string categoryCode, Guid id, [FromBody] UpdateLookupValueRequest request, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actorId)) return Unauthorized();
        return WriteResponse(await lookups.UpdateValueAsync(categoryCode, id, request, actorId, cancellationToken), false);
    }

    private IActionResult WriteResponse(LookupWriteResult result, bool created)
    {
        if (result.ErrorCode == "NOT_FOUND") return NotFound(new { success = false, error = new { code = "NOT_FOUND", message = "Lookup category or value was not found." } });
        if (result.ErrorCode == "DUPLICATE") return Conflict(new { success = false, error = new { code = "DUPLICATE", message = "This code already exists in the category." } });
        if (result.ErrorCode == "PROTECTED") return Conflict(new { success = false, error = new { code = "PROTECTED", message = "System-managed values cannot be disabled." } });
        if (result.ErrorCode is not null) return BadRequest(new { success = false, error = new { code = result.ErrorCode, message = "Enter a valid code, name, and display order." } });
        return StatusCode(created ? StatusCodes.Status201Created : StatusCodes.Status200OK, new { success = true, data = result.Value });
    }
}