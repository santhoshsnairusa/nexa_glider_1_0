using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaService.Application.Features.Apps;

namespace NexaService.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/help")]
[Route("api/apps/help")]
public sealed class HelpController : ControllerBase
{
    private readonly HelpAccessCommand helpAccess;

    public HelpController(HelpAccessCommand helpAccess)
    {
        this.helpAccess = helpAccess;
    }

    [HttpGet("registry")]
    [HttpGet("/api/v1/public/help-registry")]
    [HttpGet("/api/apps/public/help-registry")]
    public async Task<IActionResult> GetAuthorizedRegistry(
        [FromQuery] bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(new
            {
                success = false,
                data = (object?)null,
                error = new { code = "UNAUTHORIZED", message = "Authentication required to access help documentation." }
            });
        }

        var result = await helpAccess.GetAuthorizedRegistryAsync(userId, GetJwtRoles(), includeArchived, cancellationToken);
        if (result is null)
        {
            return Unauthorized(new
            {
                success = false,
                data = (object?)null,
                error = new { code = "UNAUTHORIZED", message = "Active user session is required." }
            });
        }

        return Ok(new
        {
            success = true,
            data = new
            {
                projects = result.Projects,
                authorizedProjectCodes = result.AuthorizedProjectCodes,
                isPlatformAdmin = result.IsPlatformAdmin
            },
            error = (object?)null
        });
    }

    [HttpGet("projects/{projectCode}/authorize")]
    public async Task<IActionResult> AuthorizeProject(
        string projectCode,
        CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(new
            {
                success = false,
                data = (object?)null,
                error = new { code = "UNAUTHORIZED", message = "Authentication required to access help documentation." }
            });
        }

        var result = await helpAccess.AuthorizeProjectAsync(userId, GetJwtRoles(), projectCode, cancellationToken);
        if (result.ErrorCode == "UNAUTHORIZED")
        {
            return Unauthorized(new
            {
                success = false,
                data = (object?)null,
                error = new { code = result.ErrorCode, message = result.ErrorMessage }
            });
        }

        if (!result.IsAuthorized)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                success = false,
                data = new { authorized = false, projectCode = result.ProjectCode },
                error = new { code = result.ErrorCode ?? "HELP_ACCESS_DENIED", message = result.ErrorMessage ?? "You are not authorized to access help for this application." }
            });
        }

        return Ok(new
        {
            success = true,
            data = new { authorized = true, projectCode = result.ProjectCode },
            error = (object?)null
        });
    }

    private IReadOnlyCollection<string> GetJwtRoles() =>
        User.FindAll("roles")
            .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
}
