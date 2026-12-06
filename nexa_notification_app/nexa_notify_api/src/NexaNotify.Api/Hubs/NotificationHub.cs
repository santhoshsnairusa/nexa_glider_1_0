using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using NexaNotify.Api.Authentication;
using NexaNotify.Application.Abstractions;
using NexaNotify.Application.Contracts;
using NexaNotify.Domain.Constants;

namespace NexaNotify.Api.Hubs;

public static class NotificationGroupNames
{
    public static string ForTarget(string tenantId, string targetType, string targetValue)
        => $"tenant:{tenantId.Trim().ToLowerInvariant()}:{targetType.Trim().ToLowerInvariant()}:{targetValue.Trim().ToLowerInvariant()}";
}

[Authorize]
public sealed class NotificationHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var httpContext = Context.GetHttpContext();
        if (httpContext is null || Context.User is null)
        {
            Context.Abort();
            return;
        }

        var queryTenant = httpContext.Request.Query["tenantId"].FirstOrDefault();
        var (caller, errorCode, _) = CallerContextResolver.Resolve(Context.User, httpContext.Request, queryTenant);
        if (errorCode is not null || caller is null || caller.IsApiKey)
        {
            Context.Abort();
            return;
        }

        Context.Items["tenantId"] = caller.TenantId;
        Context.Items["userId"] = caller.ActorId;
        Context.Items["isPlatformAdmin"] = caller.IsPlatformAdmin;

        await Groups.AddToGroupAsync(Context.ConnectionId, NotificationGroupNames.ForTarget(caller.TenantId, NotifyConstants.TargetTypes.User, caller.ActorId));
        foreach (var role in caller.Roles)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, NotificationGroupNames.ForTarget(caller.TenantId, NotifyConstants.TargetTypes.Role, role));
        }

        await base.OnConnectedAsync();
    }

    public async Task SubscribePage(string pageKey)
    {
        var tenantId = RequireTenantId();
        if (string.IsNullOrWhiteSpace(pageKey)) throw new HubException("Page key is required.");
        await Groups.AddToGroupAsync(Context.ConnectionId, NotificationGroupNames.ForTarget(tenantId, NotifyConstants.TargetTypes.Page, pageKey));
    }

    public async Task UnsubscribePage(string pageKey)
    {
        var tenantId = RequireTenantId();
        if (string.IsNullOrWhiteSpace(pageKey)) return;
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, NotificationGroupNames.ForTarget(tenantId, NotifyConstants.TargetTypes.Page, pageKey));
    }

    public async Task SubscribeComponent(string componentKey)
    {
        var tenantId = RequireTenantId();
        if (string.IsNullOrWhiteSpace(componentKey)) throw new HubException("Component key is required.");
        await Groups.AddToGroupAsync(Context.ConnectionId, NotificationGroupNames.ForTarget(tenantId, NotifyConstants.TargetTypes.Component, componentKey));
    }

    public async Task UnsubscribeComponent(string componentKey)
    {
        var tenantId = RequireTenantId();
        if (string.IsNullOrWhiteSpace(componentKey)) return;
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, NotificationGroupNames.ForTarget(tenantId, NotifyConstants.TargetTypes.Component, componentKey));
    }

    public async Task SubscribeResource(string resourceKey)
    {
        var tenantId = RequireTenantId();
        if (string.IsNullOrWhiteSpace(resourceKey)) throw new HubException("Resource key is required.");
        await Groups.AddToGroupAsync(Context.ConnectionId, NotificationGroupNames.ForTarget(tenantId, NotifyConstants.TargetTypes.Resource, resourceKey));
    }

    public async Task UnsubscribeResource(string resourceKey)
    {
        var tenantId = RequireTenantId();
        if (string.IsNullOrWhiteSpace(resourceKey)) return;
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, NotificationGroupNames.ForTarget(tenantId, NotifyConstants.TargetTypes.Resource, resourceKey));
    }

    private string RequireTenantId()
    {
        if (Context.Items.TryGetValue("tenantId", out var val) && val is string tenant && !string.IsNullOrWhiteSpace(tenant))
            return tenant;
        throw new HubException("Unauthorized SignalR session.");
    }
}

public sealed class SignalRRealtimeDispatcher : IRealtimeDispatcher
{
    private readonly IHubContext<NotificationHub> hubContext;

    public SignalRRealtimeDispatcher(IHubContext<NotificationHub> hubContext) => this.hubContext = hubContext;

    public async Task<bool> DispatchAsync(RealtimeDispatchMessage message, CancellationToken cancellationToken = default)
    {
        var group = NotificationGroupNames.ForTarget(message.TenantId, message.TargetType, message.TargetValue);
        await hubContext.Clients.Group(group).SendAsync("ReceiveNotification", message, cancellationToken);
        return true;
    }
}
