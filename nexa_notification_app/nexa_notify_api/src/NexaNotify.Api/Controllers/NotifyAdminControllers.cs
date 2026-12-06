using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaNotify.Api.Authentication;
using NexaNotify.Application.Contracts;
using NexaNotify.Application.Extensibility;
using NexaNotify.Application.Services;

namespace NexaNotify.Api.Controllers;

public abstract class NotifyControllerBase : ControllerBase
{
    protected IActionResult ErrorResult(int statusCode, string code, string message)
        => StatusCode(statusCode, new { success = false, data = (object?)null, error = new { code, message } });

    protected IActionResult OkEnvelope<T>(T data, int statusCode = StatusCodes.Status200OK)
        => StatusCode(statusCode, new { success = true, data, error = (object?)null });

    protected IActionResult FromResult<T>(NotifyResult<T> result, int successStatus = StatusCodes.Status200OK)
    {
        if (result.Succeeded) return OkEnvelope(result.Data, successStatus);
        var status = result.ErrorCode switch
        {
            "UNAUTHORIZED" => StatusCodes.Status401Unauthorized,
            "FORBIDDEN" or "TENANT_ISOLATION_VIOLATION" => StatusCodes.Status403Forbidden,
            "APPLICATION_NOT_FOUND" or "CREDENTIAL_NOT_FOUND" or "EVENT_DEFINITION_NOT_FOUND" or
            "CONNECTION_NOT_FOUND" or "TEMPLATE_NOT_FOUND" or "RULE_NOT_FOUND" or "DELIVERY_NOT_FOUND" => StatusCodes.Status404NotFound,
            "DUPLICATE_APPLICATION" or "DUPLICATE_EVENT_VERSION" or "DUPLICATE_TEMPLATE" => StatusCodes.Status409Conflict,
            "QUOTA_EXCEEDED" => StatusCodes.Status429TooManyRequests,
            _ => StatusCodes.Status400BadRequest
        };
        return ErrorResult(status, result.ErrorCode!, result.ErrorMessage ?? "Request failed.");
    }

    protected (CallerContext? Caller, IActionResult? Failure) RequireCaller(bool requireAdmin = false)
    {
        var (ctx, errCode, errMsg) = CallerContextResolver.Resolve(User, Request);
        if (errCode is not null || ctx is null)
            return (null, ErrorResult(errCode == "UNAUTHORIZED" ? 401 : 403, errCode ?? "UNAUTHORIZED", errMsg ?? "Unauthorized."));
        if (requireAdmin && !CallerContextResolver.CanManageConfig(ctx))
            return (null, ErrorResult(403, "FORBIDDEN", "Administrator permissions are required for this action."));
        return (ctx, null);
    }
}

[ApiController]
[Route("api/v1/applications")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class ApplicationsController : NotifyControllerBase
{
    private readonly ApplicationRegistryService service;
    public ApplicationsController(ApplicationRegistryService service) => this.service = service;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        return OkEnvelope(await service.ListAsync(caller!.TenantId, ct));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateApplicationRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await service.CreateAsync(caller!.TenantId, caller.ActorId, req, ct), StatusCodes.Status201Created);
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateApplicationRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await service.UpdateAsync(caller!.TenantId, caller.ActorId, id, req, ct));
    }

    [HttpGet("{id:guid}/credentials")]
    public async Task<IActionResult> ListCredentials(Guid id, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return OkEnvelope(await service.ListCredentialsAsync(caller!.TenantId, id, ct));
    }

    [HttpPost("{id:guid}/credentials")]
    public async Task<IActionResult> IssueCredential(Guid id, [FromBody] CreateCredentialRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await service.IssueCredentialAsync(caller!.TenantId, caller.ActorId, id, req, ct), StatusCodes.Status201Created);
    }

    [HttpDelete("{id:guid}/credentials/{credentialId:guid}")]
    public async Task<IActionResult> RevokeCredential(Guid id, Guid credentialId, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await service.RevokeCredentialAsync(caller!.TenantId, caller.ActorId, id, credentialId, ct));
    }
}

[ApiController]
[Route("api/v1/events")]
public sealed class EventsController : NotifyControllerBase
{
    private readonly EventCatalogService catalog;
    private readonly EventPublishService publisher;

    public EventsController(EventCatalogService catalog, EventPublishService publisher)
    {
        this.catalog = catalog;
        this.publisher = publisher;
    }

    [HttpGet("catalog")]
    [Authorize(AuthenticationSchemes = $"{JwtBearerDefaults.AuthenticationScheme},{ApiKeyAuthenticationOptions.SchemeName}")]
    public async Task<IActionResult> ListCatalog([FromQuery] Guid? applicationId, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        if (caller!.IsApiKey && !caller.Scopes.Contains("events:read"))
            return ErrorResult(403, "MISSING_SCOPE", "API key requires 'events:read' scope.");

        var scopedApp = caller.IsApiKey ? caller.BoundApplicationId : applicationId;
        return OkEnvelope(await catalog.ListAsync(caller.TenantId, scopedApp, ct));
    }

    [HttpPost("catalog")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public async Task<IActionResult> DefineEvent([FromBody] CreateEventDefinitionRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await catalog.CreateAsync(caller!.TenantId, caller.ActorId, req, ct), StatusCodes.Status201Created);
    }

    [HttpPatch("catalog/{id:guid}")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public async Task<IActionResult> UpdateEvent(Guid id, [FromBody] UpdateEventDefinitionRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await catalog.UpdateAsync(caller!.TenantId, caller.ActorId, id, req, ct));
    }

    [HttpPost("publish")]
    [Authorize(AuthenticationSchemes = $"{JwtBearerDefaults.AuthenticationScheme},{ApiKeyAuthenticationOptions.SchemeName}")]
    public async Task<IActionResult> Publish([FromBody] PublishEventRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;

        Guid appId;
        if (caller!.IsApiKey)
        {
            if (!caller.Scopes.Contains("events:publish"))
                return ErrorResult(403, "MISSING_SCOPE", "API key requires 'events:publish' scope.");
            if (!caller.BoundApplicationId.HasValue)
                return ErrorResult(403, "FORBIDDEN", "API key has no bound application.");
            if (req.ApplicationId.HasValue && req.ApplicationId.Value != caller.BoundApplicationId.Value)
                return ErrorResult(403, "APPLICATION_SCOPE_VIOLATION", "API key cannot publish on behalf of another application.");
            appId = caller.BoundApplicationId.Value;
        }
        else
        {
            if (!CallerContextResolver.CanManageConfig(caller))
                return ErrorResult(403, "FORBIDDEN", "Publishing via user session requires admin permissions; use a scoped API key for services.");
            if (!req.ApplicationId.HasValue)
                return ErrorResult(400, "APPLICATION_ID_REQUIRED", "applicationId is required when publishing with a user token.");
            appId = req.ApplicationId.Value;
        }

        var result = await publisher.PublishAsync(caller.TenantId, appId, caller.ActorId, req, ct);
        return FromResult(result, result.Data?.Deduplicated == true ? StatusCodes.Status200OK : StatusCodes.Status202Accepted);
    }
}

[ApiController]
[Route("api/v1/connections")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class ConnectionsController : NotifyControllerBase
{
    private readonly ConnectionService service;
    public ConnectionsController(ConnectionService service) => this.service = service;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        return OkEnvelope(new
        {
            connections = await service.ListAsync(caller!.TenantId, ct),
            catalog = ConnectorCatalog.All
        });
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateConnectionRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await service.CreateAsync(caller!.TenantId, caller.ActorId, req, ct), StatusCodes.Status201Created);
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateConnectionRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await service.UpdateAsync(caller!.TenantId, caller.ActorId, id, req, ct));
    }
}

[ApiController]
[Route("api/v1/templates")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class TemplatesController : NotifyControllerBase
{
    private readonly TemplateService service;
    public TemplatesController(TemplateService service) => this.service = service;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        return OkEnvelope(await service.ListAsync(caller!.TenantId, ct));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTemplateRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await service.CreateAsync(caller!.TenantId, caller.ActorId, req, ct), StatusCodes.Status201Created);
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateTemplateRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await service.UpdateAsync(caller!.TenantId, caller.ActorId, id, req, ct));
    }

    [HttpPost("preview")]
    public IActionResult Preview([FromBody] PreviewTemplateRequest req)
    {
        var (_, fail) = RequireCaller();
        if (fail is not null) return fail;
        return OkEnvelope(service.Preview(req));
    }
}

[ApiController]
[Route("api/v1/rules")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class RulesController : NotifyControllerBase
{
    private readonly RuleService service;
    public RulesController(RuleService service) => this.service = service;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? eventDefinitionId, [FromQuery] string? status, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        return OkEnvelope(await service.ListAsync(caller!.TenantId, eventDefinitionId, status, ct));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateRuleRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await service.CreateAsync(caller!.TenantId, caller.ActorId, req, ct), StatusCodes.Status201Created);
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateRuleRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await service.UpdateAsync(caller!.TenantId, caller.ActorId, id, req, ct));
    }

    [HttpPost("{id:guid}/test")]
    public async Task<IActionResult> TestRule(Guid id, [FromBody] TestRuleRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        return FromResult(await service.TestRuleAsync(caller!.TenantId, id, req, ct));
    }
}
