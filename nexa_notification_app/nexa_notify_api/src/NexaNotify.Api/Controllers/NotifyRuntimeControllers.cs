using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaNotify.Application.Abstractions;
using NexaNotify.Application.Contracts;
using NexaNotify.Application.Services;
using NexaNotify.Infrastructure.Channels;

namespace NexaNotify.Api.Controllers;

[ApiController]
[Route("api/v1/inbox")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class InboxController : NotifyControllerBase
{
    private readonly InboxPreferenceService service;
    public InboxController(InboxPreferenceService service) => this.service = service;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool unreadOnly = false, [FromQuery] DateTime? sinceUtc = null, [FromQuery] int limit = 50, CancellationToken ct = default)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        return OkEnvelope(await service.ListInboxAsync(caller!.TenantId, caller.ActorId, unreadOnly, sinceUtc, limit, ct));
    }

    [HttpGet("sync")]
    public async Task<IActionResult> Sync([FromQuery] DateTime? since, [FromQuery] int limit = 100, CancellationToken ct = default)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        return OkEnvelope(await service.ListInboxAsync(caller!.TenantId, caller.ActorId, unreadOnly: false, since, limit, ct));
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        var updated = await service.MarkReadAsync(caller!.TenantId, caller.ActorId, id, ct);
        return updated is null ? ErrorResult(404, "NOTIFICATION_NOT_FOUND", "Notification not found.") : OkEnvelope(updated);
    }

    [HttpPost("{id:guid}/acknowledge")]
    public async Task<IActionResult> Acknowledge(Guid id, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        var updated = await service.AcknowledgeAsync(caller!.TenantId, caller.ActorId, id, ct);
        return updated is null ? ErrorResult(404, "NOTIFICATION_NOT_FOUND", "Notification not found.") : OkEnvelope(updated);
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        var count = await service.MarkAllReadAsync(caller!.TenantId, caller.ActorId, ct);
        return OkEnvelope(new { updatedCount = count });
    }
}

[ApiController]
[Route("api/v1/preferences")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class PreferencesController : NotifyControllerBase
{
    private readonly InboxPreferenceService service;
    public PreferencesController(InboxPreferenceService service) => this.service = service;

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        return OkEnvelope(await service.GetPreferenceAsync(caller!.TenantId, caller.ActorId, ct));
    }

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] UpdateUserPreferenceRequest req, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        return OkEnvelope(await service.UpdatePreferenceAsync(caller!.TenantId, caller.ActorId, req, ct));
    }
}

[ApiController]
[Route("api/v1")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class MonitoringController : NotifyControllerBase
{
    private readonly DeliveryMonitoringService service;
    public MonitoringController(DeliveryMonitoringService service) => this.service = service;

    [HttpGet("deliveries")]
    public async Task<IActionResult> ListDeliveries([FromQuery] string? status, [FromQuery] string? actionType, [FromQuery] int limit = 100, CancellationToken ct = default)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return OkEnvelope(await service.ListDeliveriesAsync(caller!.TenantId, status, actionType, limit, ct));
    }

    [HttpPost("deliveries/{id:guid}/retry")]
    public async Task<IActionResult> RetryDelivery(Guid id, CancellationToken ct)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return FromResult(await service.RetryDeliveryAsync(caller!.TenantId, caller.ActorId, id, ct));
    }

    [HttpGet("audit")]
    public async Task<IActionResult> ListAudit([FromQuery] int limit = 100, CancellationToken ct = default)
    {
        var (caller, fail) = RequireCaller(requireAdmin: true);
        if (fail is not null) return fail;
        return OkEnvelope(await service.ListAuditLogsAsync(caller!.TenantId, limit, ct));
    }

    [HttpGet("usage")]
    public async Task<IActionResult> GetUsage(CancellationToken ct)
    {
        var (caller, fail) = RequireCaller();
        if (fail is not null) return fail;
        return OkEnvelope(await service.GetUsageAsync(caller!.TenantId, ct));
    }
}

[ApiController]
[Route("api/internal/realtime")]
[AllowAnonymous]
public sealed class InternalRealtimeController : ControllerBase
{
    private readonly IRealtimeDispatcher dispatcher;
    private readonly RealtimeDispatchOptions options;

    public InternalRealtimeController(IRealtimeDispatcher dispatcher, RealtimeDispatchOptions options)
    {
        this.dispatcher = dispatcher;
        this.options = options;
    }

    [HttpPost("dispatch")]
    public async Task<IActionResult> Dispatch([FromBody] RealtimeDispatchMessage message, CancellationToken ct)
    {
        var provided = Request.Headers["X-Nexa-Internal-Key"].FirstOrDefault() ?? string.Empty;
        var expected = options.InternalDispatchKey ?? string.Empty;
        var a = Encoding.UTF8.GetBytes(provided);
        var b = Encoding.UTF8.GetBytes(expected);
        if (expected.Length < 16 || a.Length != b.Length || !CryptographicOperations.FixedTimeEquals(a, b))
            return Unauthorized();

        await dispatcher.DispatchAsync(message, ct);
        return Accepted();
    }
}
