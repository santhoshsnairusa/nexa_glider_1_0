using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using NexaNotify.Api.Authentication;
using NexaNotify.Application.Abstractions;
using NexaNotify.Application.Contracts;
using NexaNotify.Application.Engine;
using NexaNotify.Application.Extensibility;
using NexaNotify.Application.Services;
using NexaNotify.Domain.Constants;
using NexaNotify.Domain.Entities;
using NexaNotify.Infrastructure.Security;
using Xunit;

namespace NexaNotify.IntegrationTests;

public sealed class VerticalSliceAndSecurityTests
{
    [Fact]
    public async Task Vertical_slice_register_app_publish_event_evaluate_rule_persist_inbox_push_signalr_and_sign_webhook()
    {
        var repo = new InMemoryNotifyRepository();
        var protector = new AesGcmSecretProtector(new SecretProtectorOptions { MasterKey = "integration-test-master-secret-key-32" });
        var keyHasher = new Sha256ApiKeyHasher();
        var sigSvc = new WebhookSignatureService();
        var destValidator = new WebhookDestinationValidator();

        var realtimeSent = new List<RealtimeDispatchMessage>();
        var webhookCalls = new List<(Uri Uri, string Secret, string Body, string Sig)>();

        var appSvc = new ApplicationRegistryService(repo, keyHasher);
        var eventCatalog = new EventCatalogService(repo);
        var connSvc = new ConnectionService(repo, protector, destValidator);
        var ruleSvc = new RuleService(repo);
        var publishSvc = new EventPublishService(repo, new DefaultNoOpQuotaPolicyService());
        var outboxSvc = new OutboxProcessingService(repo);
        var deliverySvc = new DeliveryProcessingService(
            repo,
            protector,
            destValidator,
            new StubWebhookDispatcher((uri, secret, evtId, jobId, evtType, body) =>
            {
                var sig = sigSvc.ComputeSignature(secret, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), body);
                webhookCalls.Add((uri, secret, body, sig));
                return new WebhookDispatchResult(true, 200, null, "wh-msg-1");
            }),
            new StubEmailAdapter(_ => new EmailDispatchResult(true, null, "smtp-1")),
            new StubRealtimeDispatcher(msg => { realtimeSent.Add(msg); return true; }));

        var tenantId = "tenant-alpha";
        var actorId = "admin-1";

        // 1. Register application & issue scoped producer API key
        var appRes = await appSvc.CreateAsync(tenantId, actorId, new CreateApplicationRequest(
            "BILLING-APP", "Billing Portal", "Invoices",
            new ApplicationCapabilitiesDto(["invoices"], ["invoice-badge"], ["invoice"], ["INBOX", "WEBHOOK"])), CancellationToken.None);
        Assert.True(appRes.Succeeded);
        var appId = appRes.Data!.Id;

        var credRes = await appSvc.IssueCredentialAsync(tenantId, actorId, appId,
            new CreateCredentialRequest("Billing Producer", ["events:publish", "events:read"], null), CancellationToken.None);
        Assert.True(credRes.Succeeded);
        var validatedKey = await appSvc.ValidateApiKeyAsync(credRes.Data!.PlainTextApiKey, CancellationToken.None);
        Assert.NotNull(validatedKey);
        Assert.Equal(tenantId, validatedKey!.TenantId);
        Assert.Equal(appId, validatedKey.ApplicationId);

        // 2. Define versioned event schema
        var schema = JsonDocument.Parse("""
            {"type":"object","required":["invoiceId","amount","recipientUserId"],"properties":{"invoiceId":{"type":"string"},"amount":{"type":"number","minimum":1},"recipientUserId":{"type":"string"}}}
            """).RootElement;
        var evtDefRes = await eventCatalog.CreateAsync(tenantId, actorId, new CreateEventDefinitionRequest(
            appId, "invoice.overdue", "1.0", "Invoice Overdue", null, "BILLING", schema, null), CancellationToken.None);
        Assert.True(evtDefRes.Succeeded);

        // 3. Create approved signed webhook connection
        var webhookSecret = "partner-webhook-secret-987654321";
        var connRes = await connSvc.CreateAsync(tenantId, actorId, new CreateConnectionRequest(
            appId, "ERP Webhook", "WEBHOOK", "https://hooks.erp-partner.invalid/notify", null, webhookSecret, true), CancellationToken.None);
        Assert.True(connRes.Succeeded);
        Assert.True(connRes.Data!.HasSecret);

        // 4. Create Active rule: Event -> Conditions -> Targets -> Actions (INBOX + WEBHOOK)
        var ruleRes = await ruleSvc.CreateAsync(tenantId, actorId, new CreateRuleRequest(
            appId,
            evtDefRes.Data!.Id,
            "High Value Overdue Alert",
            null,
            "ACTIVE",
            10,
            [new RuleConditionSpec("amount", "gte", JsonDocument.Parse("500").RootElement)],
            [new RuleTargetSpec("USER", "{{recipientUserId}}")],
            [
                new RuleActionSpec("INBOX", TitleTemplate: "Invoice {{invoiceId}} overdue", BodyTemplate: "Amount ${{amount}} is overdue.", Severity: "WARNING"),
                new RuleActionSpec("WEBHOOK", ConnectionId: connRes.Data.Id)
            ]), CancellationToken.None);
        Assert.True(ruleRes.Succeeded);

        // 5. Publish event (and verify duplicate idempotency key deduplicates!)
        var payload = JsonDocument.Parse("""{"invoiceId":"INV-900","amount":750,"recipientUserId":"user-42"}""").RootElement;
        var pub1 = await publishSvc.PublishAsync(tenantId, appId, actorId,
            new PublishEventRequest(appId, "invoice.overdue", "1.0", "idem-inv-900", "corr-1", payload), CancellationToken.None);
        Assert.True(pub1.Succeeded);
        Assert.False(pub1.Data!.Deduplicated);

        var pub2 = await publishSvc.PublishAsync(tenantId, appId, actorId,
            new PublishEventRequest(appId, "invoice.overdue", "1.0", "idem-inv-900", "corr-1", payload), CancellationToken.None);
        Assert.True(pub2.Succeeded);
        Assert.True(pub2.Data!.Deduplicated);
        Assert.Equal(pub1.Data.EventId, pub2.Data.EventId);

        // 6. Worker processes outbox -> creates 2 durable delivery jobs -> executes Inbox + SignalR + Signed Webhook
        var outboxCount = await outboxSvc.ProcessBatchAsync(10, CancellationToken.None);
        Assert.Equal(1, outboxCount);

        var deliveredCount = await deliverySvc.ProcessDueJobsAsync(10, CancellationToken.None);
        Assert.Equal(2, deliveredCount);

        // Verify durable inbox persisted
        var inboxSvc = new InboxPreferenceService(repo);
        var inboxPage = await inboxSvc.ListInboxAsync(tenantId, "user-42", unreadOnly: true, sinceUtc: null, limit: 20, CancellationToken.None);
        Assert.Single(inboxPage.Items);
        Assert.Equal("Invoice INV-900 overdue", inboxPage.Items.First().Title);
        Assert.Equal(1, inboxPage.UnreadCount);

        // Verify SignalR live dispatch received
        Assert.Single(realtimeSent);
        Assert.Equal("user-42", realtimeSent[0].TargetValue);
        Assert.Equal(inboxPage.Items.First().Id, realtimeSent[0].InboxNotificationId);

        // Verify signed webhook sent with valid HMAC signature
        Assert.Single(webhookCalls);
        Assert.Equal("https://hooks.erp-partner.invalid/notify", webhookCalls[0].Uri.ToString());
        Assert.True(sigSvc.VerifySignature(webhookSecret, webhookCalls[0].Sig, webhookCalls[0].Body));
    }

    [Fact]
    public async Task Retries_bounded_and_manual_retry_plus_offline_inbox_recovery_work()
    {
        var repo = new InMemoryNotifyRepository();
        var protector = new AesGcmSecretProtector(new SecretProtectorOptions { MasterKey = "integration-test-master-secret-key-32" });
        var destValidator = new WebhookDestinationValidator();

        var shouldFail = true;
        var deliverySvc = new DeliveryProcessingService(
            repo,
            protector,
            destValidator,
            new StubWebhookDispatcher((_, _, _, _, _, _) =>
                shouldFail ? new WebhookDispatchResult(false, 503, "Upstream unavailable") : new WebhookDispatchResult(true, 200, null, "ok-1")),
            new StubEmailAdapter(_ => new EmailDispatchResult(false, "SMTP offline")),
            new StubRealtimeDispatcher(_ => false)); // Simulate SignalR offline!

        var conn = new NotifyConnection
        {
            Id = Guid.NewGuid(),
            TenantId = "t1",
            Name = "Flaky Webhook",
            ChannelType = "WEBHOOK",
            EndpointUrl = "https://hooks.partner.invalid/flaky",
            EncryptedSecret = protector.Protect("secret-key-1234567890"),
            Status = "ACTIVE",
            IsApproved = true
        };
        await repo.AddConnectionAsync(conn, CancellationToken.None);

        var job = new DeliveryJob
        {
            Id = Guid.NewGuid(),
            TenantId = "t1",
            PublishedEventId = Guid.NewGuid(),
            RuleId = Guid.NewGuid(),
            ConnectionId = conn.Id,
            IdempotencyKey = "retry-job-1",
            ActionType = NotifyConstants.ActionTypes.Webhook,
            TargetType = NotifyConstants.TargetTypes.Integration,
            TargetValue = conn.Id.ToString(),
            PayloadJson = """{"eventType":"order.failed"}""",
            Status = NotifyConstants.JobStatuses.Pending,
            MaxAttempts = 2,
            NextAttemptAt = DateTime.UtcNow.AddSeconds(-1),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await repo.TryAddDeliveryJobAsync(job, CancellationToken.None);

        // Attempt 1 -> RETRYING
        await deliverySvc.ProcessDueJobsAsync(10, CancellationToken.None);
        Assert.Equal(NotifyConstants.JobStatuses.Retrying, job.Status);
        Assert.Equal(1, job.AttemptCount);

        // Attempt 2 -> FAILED (bounded retry exhausted)
        job.NextAttemptAt = DateTime.UtcNow.AddSeconds(-1);
        await deliverySvc.ProcessDueJobsAsync(10, CancellationToken.None);
        Assert.Equal(NotifyConstants.JobStatuses.Failed, job.Status);
        Assert.Equal(2, job.AttemptCount);

        // Manual retry via DeliveryMonitoringService -> recovers and SUCCEEDS
        shouldFail = false;
        var monitor = new DeliveryMonitoringService(repo);
        var retryRes = await monitor.RetryDeliveryAsync("t1", "admin-1", job.Id, CancellationToken.None);
        Assert.True(retryRes.Succeeded);
        await deliverySvc.ProcessDueJobsAsync(10, CancellationToken.None);
        Assert.Equal(NotifyConstants.JobStatuses.Succeeded, job.Status);

        // Offline recovery: INBOX job succeeds durably even when SignalR dispatcher returns false
        var inboxJob = new DeliveryJob
        {
            Id = Guid.NewGuid(),
            TenantId = "t1",
            PublishedEventId = Guid.NewGuid(),
            RuleId = Guid.NewGuid(),
            IdempotencyKey = "offline-inbox-1",
            ActionType = NotifyConstants.ActionTypes.Inbox,
            TargetType = NotifyConstants.TargetTypes.User,
            TargetValue = "offline-user",
            PayloadJson = """{"eventType":"system.notice","title":"Missed while offline","body":"Synced on reconnect"}""",
            Status = NotifyConstants.JobStatuses.Pending,
            NextAttemptAt = DateTime.UtcNow.AddSeconds(-1),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await repo.TryAddDeliveryJobAsync(inboxJob, CancellationToken.None);
        await deliverySvc.ProcessDueJobsAsync(10, CancellationToken.None);
        Assert.Equal(NotifyConstants.JobStatuses.Succeeded, inboxJob.Status);

        var inboxSvc = new InboxPreferenceService(repo);
        var synced = await inboxSvc.ListInboxAsync("t1", "offline-user", false, DateTime.UtcNow.AddMinutes(-5), 20, CancellationToken.None);
        Assert.Single(synced.Items);
        Assert.Equal("Missed while offline", synced.Items.First().Title);
    }

    [Fact]
    public async Task Authorization_and_tenant_isolation_block_cross_tenant_and_coming_soon_connections()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers["X-Nexa-Tenant-Id"] = "tenant-b";

        var tenantAUser = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", "user-a"),
            new Claim("tenantId", "tenant-a"),
            new Claim("roles", "USER")
        ], "Bearer"));

        var (_, errCode, _) = CallerContextResolver.Resolve(tenantAUser, ctx.Request);
        Assert.Equal("TENANT_ISOLATION_VIOLATION", errCode);

        // Coming Soon channel rejected cleanly on connection create
        var repo = new InMemoryNotifyRepository();
        var connSvc = new ConnectionService(
            repo,
            new AesGcmSecretProtector(new SecretProtectorOptions { MasterKey = "integration-test-master-secret-key-32" }),
            new WebhookDestinationValidator());
        var smsRes = await connSvc.CreateAsync("tenant-a", "admin-1", new CreateConnectionRequest(null, "SMS Provider", "SMS", null, null, "key", true), CancellationToken.None);
        Assert.False(smsRes.Succeeded);
        Assert.Equal("CHANNEL_COMING_SOON", smsRes.ErrorCode);
    }
}

internal sealed class StubWebhookDispatcher(Func<Uri, string, Guid, Guid, string, string, WebhookDispatchResult> fn) : IWebhookDispatcher
{
    public Task<WebhookDispatchResult> DispatchAsync(Uri endpointUri, string secret, Guid eventId, Guid deliveryJobId, string eventType, string rawJsonPayload, CancellationToken cancellationToken = default)
        => Task.FromResult(fn(endpointUri, secret, eventId, deliveryJobId, eventType, rawJsonPayload));
}

internal sealed class StubEmailAdapter(Func<EmailDispatchRequest, EmailDispatchResult> fn) : IEmailChannelAdapter
{
    public Task<EmailDispatchResult> SendAsync(EmailDispatchRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult(fn(request));
}

internal sealed class StubRealtimeDispatcher(Func<RealtimeDispatchMessage, bool> fn) : IRealtimeDispatcher
{
    public Task<bool> DispatchAsync(RealtimeDispatchMessage message, CancellationToken cancellationToken = default)
        => Task.FromResult(fn(message));
}

internal sealed class InMemoryNotifyRepository : INotifyRepository
{
    private readonly List<NotifyApplication> apps = [];
    private readonly List<ApiCredential> creds = [];
    private readonly List<EventDefinition> eventDefs = [];
    private readonly List<NotifyConnection> connections = [];
    private readonly List<NotificationTemplate> templates = [];
    private readonly List<NotificationRule> rules = [];
    private readonly List<PublishedEvent> events = [];
    private readonly List<OutboxEvent> outbox = [];
    private readonly List<DeliveryJob> jobs = [];
    private readonly List<InboxNotification> inbox = [];
    private readonly List<UserPreference> prefs = [];
    private readonly List<NotifyAuditLog> audits = [];

    public Task<IReadOnlyCollection<NotifyApplication>> ListApplicationsAsync(string tenantId, CancellationToken ct) => Task.FromResult<IReadOnlyCollection<NotifyApplication>>(apps.Where(x => x.TenantId == tenantId).ToArray());
    public Task<NotifyApplication?> GetApplicationAsync(string tenantId, Guid id, CancellationToken ct) => Task.FromResult(apps.SingleOrDefault(x => x.TenantId == tenantId && x.Id == id));
    public Task<NotifyApplication?> GetApplicationByCodeAsync(string tenantId, string code, CancellationToken ct) => Task.FromResult(apps.SingleOrDefault(x => x.TenantId == tenantId && x.Code == code));
    public Task AddApplicationAsync(NotifyApplication app, CancellationToken ct) { apps.Add(app); return Task.CompletedTask; }
    public Task UpdateApplicationAsync(NotifyApplication app, CancellationToken ct) => Task.CompletedTask;

    public Task<IReadOnlyCollection<ApiCredential>> ListCredentialsAsync(string tenantId, Guid applicationId, CancellationToken ct) => Task.FromResult<IReadOnlyCollection<ApiCredential>>(creds.Where(x => x.TenantId == tenantId && x.ApplicationId == applicationId).ToArray());
    public Task AddCredentialAsync(ApiCredential credential, CancellationToken ct) { creds.Add(credential); return Task.CompletedTask; }
    public Task<ApiCredential?> GetCredentialAsync(string tenantId, Guid applicationId, Guid credentialId, CancellationToken ct) => Task.FromResult(creds.SingleOrDefault(x => x.TenantId == tenantId && x.ApplicationId == applicationId && x.Id == credentialId));
    public Task<ApiCredential?> FindActiveCredentialByPrefixAsync(string prefix, CancellationToken ct) => Task.FromResult(creds.SingleOrDefault(x => x.KeyPrefix == prefix && x.Status == "ACTIVE" && x.RevokedAt == null));
    public Task UpdateCredentialAsync(ApiCredential credential, CancellationToken ct) => Task.CompletedTask;

    public Task<IReadOnlyCollection<EventDefinition>> ListEventDefinitionsAsync(string tenantId, Guid? applicationId, CancellationToken ct) => Task.FromResult<IReadOnlyCollection<EventDefinition>>(eventDefs.Where(x => x.TenantId == tenantId && (!applicationId.HasValue || x.ApplicationId == applicationId)).ToArray());
    public Task<EventDefinition?> GetEventDefinitionAsync(string tenantId, Guid id, CancellationToken ct) => Task.FromResult(eventDefs.SingleOrDefault(x => x.TenantId == tenantId && x.Id == id));
    public Task<EventDefinition?> FindEventDefinitionAsync(string tenantId, Guid applicationId, string eventType, string? version, CancellationToken ct)
        => Task.FromResult(eventDefs.Where(x => x.TenantId == tenantId && x.ApplicationId == applicationId && x.EventType == eventType && (string.IsNullOrWhiteSpace(version) || x.Version == version)).OrderByDescending(x => x.Version).FirstOrDefault());
    public Task AddEventDefinitionAsync(EventDefinition definition, CancellationToken ct) { eventDefs.Add(definition); return Task.CompletedTask; }
    public Task UpdateEventDefinitionAsync(EventDefinition definition, CancellationToken ct) => Task.CompletedTask;

    public Task<IReadOnlyCollection<NotifyConnection>> ListConnectionsAsync(string tenantId, CancellationToken ct) => Task.FromResult<IReadOnlyCollection<NotifyConnection>>(connections.Where(x => x.TenantId == tenantId).ToArray());
    public Task<NotifyConnection?> GetConnectionAsync(string tenantId, Guid id, CancellationToken ct) => Task.FromResult(connections.SingleOrDefault(x => x.TenantId == tenantId && x.Id == id));
    public Task AddConnectionAsync(NotifyConnection connection, CancellationToken ct) { connections.Add(connection); return Task.CompletedTask; }
    public Task UpdateConnectionAsync(NotifyConnection connection, CancellationToken ct) => Task.CompletedTask;

    public Task<IReadOnlyCollection<NotificationTemplate>> ListTemplatesAsync(string tenantId, CancellationToken ct) => Task.FromResult<IReadOnlyCollection<NotificationTemplate>>(templates.Where(x => x.TenantId == tenantId).ToArray());
    public Task<NotificationTemplate?> GetTemplateAsync(string tenantId, Guid id, CancellationToken ct) => Task.FromResult(templates.SingleOrDefault(x => x.TenantId == tenantId && x.Id == id));
    public Task<NotificationTemplate?> GetTemplateByCodeAsync(string tenantId, string code, CancellationToken ct) => Task.FromResult(templates.SingleOrDefault(x => x.TenantId == tenantId && x.Code == code));
    public Task AddTemplateAsync(NotificationTemplate template, CancellationToken ct) { templates.Add(template); return Task.CompletedTask; }
    public Task UpdateTemplateAsync(NotificationTemplate template, CancellationToken ct) => Task.CompletedTask;

    public Task<IReadOnlyCollection<NotificationRule>> ListRulesAsync(string tenantId, Guid? eventDefinitionId, string? status, CancellationToken ct)
        => Task.FromResult<IReadOnlyCollection<NotificationRule>>(rules.Where(x => x.TenantId == tenantId && (!eventDefinitionId.HasValue || x.EventDefinitionId == eventDefinitionId) && (string.IsNullOrWhiteSpace(status) || x.Status == status)).ToArray());
    public Task<NotificationRule?> GetRuleAsync(string tenantId, Guid id, CancellationToken ct) => Task.FromResult(rules.SingleOrDefault(x => x.TenantId == tenantId && x.Id == id));
    public Task AddRuleAsync(NotificationRule rule, CancellationToken ct) { rules.Add(rule); return Task.CompletedTask; }
    public Task UpdateRuleAsync(NotificationRule rule, CancellationToken ct) => Task.CompletedTask;

    public Task<PublishedEvent?> FindPublishedEventByIdempotencyKeyAsync(string tenantId, Guid applicationId, string idempotencyKey, CancellationToken ct)
        => Task.FromResult(events.SingleOrDefault(x => x.TenantId == tenantId && x.ApplicationId == applicationId && x.IdempotencyKey == idempotencyKey));
    public Task<OutboxEvent?> GetOutboxByPublishedEventIdAsync(Guid publishedEventId, CancellationToken ct)
        => Task.FromResult(outbox.FirstOrDefault(x => x.PublishedEventId == publishedEventId));
    public Task<(PublishedEvent Event, OutboxEvent Outbox)> AddPublishedEventWithOutboxAsync(PublishedEvent evt, OutboxEvent ob, CancellationToken ct)
    { events.Add(evt); outbox.Add(ob); return Task.FromResult((evt, ob)); }
    public Task<PublishedEvent?> GetPublishedEventByIdAsync(Guid publishedEventId, CancellationToken ct) => Task.FromResult(events.SingleOrDefault(x => x.Id == publishedEventId));
    public Task UpdatePublishedEventAsync(PublishedEvent evt, CancellationToken ct) => Task.CompletedTask;

    public Task<IReadOnlyCollection<OutboxEvent>> ClaimPendingOutboxAsync(int batchSize, DateTime utcNow, CancellationToken ct)
    {
        var items = outbox.Where(x => (x.Status == "PENDING" || x.Status == "RETRYING") && x.NextAttemptAt <= utcNow).Take(batchSize).ToArray();
        foreach (var i in items) i.Status = "PROCESSING";
        return Task.FromResult<IReadOnlyCollection<OutboxEvent>>(items);
    }
    public Task UpdateOutboxAsync(OutboxEvent ob, CancellationToken ct) => Task.CompletedTask;

    public Task<bool> TryAddDeliveryJobAsync(DeliveryJob job, CancellationToken ct)
    {
        if (jobs.Any(x => x.IdempotencyKey == job.IdempotencyKey)) return Task.FromResult(false);
        jobs.Add(job);
        return Task.FromResult(true);
    }
    public Task<IReadOnlyCollection<DeliveryJob>> ClaimDueDeliveryJobsAsync(int batchSize, DateTime utcNow, CancellationToken ct)
    {
        var due = jobs.Where(x => (x.Status == "PENDING" || x.Status == "RETRYING") && x.NextAttemptAt <= utcNow).Take(batchSize).ToArray();
        foreach (var j in due) j.Status = "PROCESSING";
        return Task.FromResult<IReadOnlyCollection<DeliveryJob>>(due);
    }
    public Task<DeliveryJob?> GetDeliveryJobAsync(string tenantId, Guid id, CancellationToken ct) => Task.FromResult(jobs.SingleOrDefault(x => x.TenantId == tenantId && x.Id == id));
    public Task<IReadOnlyCollection<DeliveryJob>> ListDeliveryJobsAsync(string tenantId, string? status, string? actionType, int limit, CancellationToken ct)
        => Task.FromResult<IReadOnlyCollection<DeliveryJob>>(jobs.Where(x => x.TenantId == tenantId && (string.IsNullOrWhiteSpace(status) || x.Status == status) && (string.IsNullOrWhiteSpace(actionType) || x.ActionType == actionType)).Take(limit).ToArray());
    public Task UpdateDeliveryJobAsync(DeliveryJob job, CancellationToken ct) => Task.CompletedTask;

    public Task<InboxNotification> UpsertInboxNotificationAsync(InboxNotification notification, CancellationToken ct)
    {
        var existing = inbox.SingleOrDefault(x => x.DeliveryJobId == notification.DeliveryJobId && x.UserId == notification.UserId);
        if (existing is not null) return Task.FromResult(existing);
        inbox.Add(notification);
        return Task.FromResult(notification);
    }
    public Task<(IReadOnlyCollection<InboxNotification> Items, int UnreadCount, int TotalCount)> ListInboxAsync(string tenantId, string userId, bool unreadOnly, DateTime? sinceUtc, int limit, CancellationToken ct)
    {
        var all = inbox.Where(x => x.TenantId == tenantId && x.UserId == userId).ToArray();
        var filtered = all.Where(x => (!unreadOnly || !x.IsRead) && (!sinceUtc.HasValue || x.CreatedAt >= sinceUtc.Value)).Take(limit).ToArray();
        return Task.FromResult<(IReadOnlyCollection<InboxNotification>, int, int)>((filtered, all.Count(x => !x.IsRead), all.Length));
    }
    public Task<InboxNotification?> MarkInboxReadAsync(string tenantId, string userId, Guid notificationId, DateTime utcNow, CancellationToken ct)
    {
        var item = inbox.SingleOrDefault(x => x.TenantId == tenantId && x.UserId == userId && x.Id == notificationId);
        if (item is not null) { item.IsRead = true; item.ReadAt = utcNow; }
        return Task.FromResult(item);
    }
    public Task<InboxNotification?> MarkInboxAcknowledgedAsync(string tenantId, string userId, Guid notificationId, DateTime utcNow, CancellationToken ct)
    {
        var item = inbox.SingleOrDefault(x => x.TenantId == tenantId && x.UserId == userId && x.Id == notificationId);
        if (item is not null) { item.IsRead = true; item.ReadAt ??= utcNow; item.AcknowledgedAt = utcNow; }
        return Task.FromResult(item);
    }
    public Task<int> MarkAllInboxReadAsync(string tenantId, string userId, DateTime utcNow, CancellationToken ct)
    {
        var unread = inbox.Where(x => x.TenantId == tenantId && x.UserId == userId && !x.IsRead).ToArray();
        foreach (var i in unread) { i.IsRead = true; i.ReadAt = utcNow; }
        return Task.FromResult(unread.Length);
    }

    public Task<UserPreference?> GetUserPreferenceAsync(string tenantId, string userId, CancellationToken ct) => Task.FromResult(prefs.SingleOrDefault(x => x.TenantId == tenantId && x.UserId == userId));
    public Task<UserPreference> UpsertUserPreferenceAsync(UserPreference preference, CancellationToken ct)
    {
        prefs.RemoveAll(x => x.TenantId == preference.TenantId && x.UserId == preference.UserId);
        prefs.Add(preference);
        return Task.FromResult(preference);
    }
    public Task AddAuditLogAsync(NotifyAuditLog log, CancellationToken ct) { audits.Add(log); return Task.CompletedTask; }
    public Task<IReadOnlyCollection<NotifyAuditLog>> ListAuditLogsAsync(string tenantId, int limit, CancellationToken ct) => Task.FromResult<IReadOnlyCollection<NotifyAuditLog>>(audits.Where(x => x.TenantId == tenantId).Take(limit).ToArray());
    public Task<UsageSummaryDto> GetUsageSummaryAsync(string tenantId, DateTime sinceUtc, CancellationToken ct)
        => Task.FromResult(new UsageSummaryDto(tenantId, apps.Count, eventDefs.Count, rules.Count(r => r.Status == "ACTIVE"), events.Count, jobs.Count(j => j.Status == "SUCCEEDED"), jobs.Count(j => j.Status == "FAILED"), jobs.Count(j => j.Status == "SUPPRESSED"), jobs.Count(j => j.Status == "PENDING"), new Dictionary<string, int>(), new QuotaStatusDto(100000, events.Count, false, ""), new BillingPlaceholderDto(false, 0, 0, "DEFERRED", "")));
}
