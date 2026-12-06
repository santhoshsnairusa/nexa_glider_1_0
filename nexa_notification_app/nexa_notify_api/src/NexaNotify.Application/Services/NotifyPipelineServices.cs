using System.Text.Json;
using NexaNotify.Application.Abstractions;
using NexaNotify.Application.Contracts;
using NexaNotify.Application.Engine;
using NexaNotify.Application.Extensibility;
using NexaNotify.Domain.Constants;
using NexaNotify.Domain.Entities;

namespace NexaNotify.Application.Services;

public sealed class EventPublishService
{
    private readonly INotifyRepository repo;
    private readonly IQuotaPolicyService quotaPolicy;

    public EventPublishService(INotifyRepository repo, IQuotaPolicyService quotaPolicy)
    {
        this.repo = repo;
        this.quotaPolicy = quotaPolicy;
    }

    public async Task<NotifyResult<PublishEventResponseDto>> PublishAsync(
        string tenantId,
        Guid applicationId,
        string? actorUserId,
        PublishEventRequest req,
        CancellationToken ct)
    {
        var app = await repo.GetApplicationAsync(tenantId, applicationId, ct);
        if (app is null || app.Status != "ACTIVE")
            return NotifyResult<PublishEventResponseDto>.Fail("APPLICATION_INACTIVE", "Application is not registered or active in this tenant.");

        var quota = await quotaPolicy.CheckEventQuotaAsync(tenantId, ct);
        if (!quota.Allowed)
            return NotifyResult<PublishEventResponseDto>.Fail("QUOTA_EXCEEDED", quota.Reason ?? "Monthly event quota exceeded.");

        var idempotencyKey = string.IsNullOrWhiteSpace(req.IdempotencyKey) ? null : req.IdempotencyKey.Trim();
        if (idempotencyKey is not null)
        {
            var existing = await repo.FindPublishedEventByIdempotencyKeyAsync(tenantId, applicationId, idempotencyKey, ct);
            if (existing is not null)
            {
                var existingOutbox = await repo.GetOutboxByPublishedEventIdAsync(existing.Id, ct);
                return NotifyResult<PublishEventResponseDto>.Ok(new PublishEventResponseDto(
                    existing.Id,
                    existingOutbox?.Id ?? Guid.Empty,
                    existing.EventType,
                    existing.EventVersion,
                    Deduplicated: true,
                    existing.PublishedAt));
            }
        }

        var eventDef = await repo.FindEventDefinitionAsync(tenantId, applicationId, req.EventType?.Trim() ?? string.Empty, req.Version?.Trim(), ct);
        if (eventDef is null || eventDef.Status != "ACTIVE")
            return NotifyResult<PublishEventResponseDto>.Fail("EVENT_NOT_REGISTERED", $"Active event definition '{req.EventType}' was not found for this application.");

        var schema = NotifyJson.ParseOrEmptyObject(eventDef.PayloadSchemaJson);
        var errors = PayloadSchemaValidator.Validate(schema, req.Payload);
        if (errors.Count > 0)
            return NotifyResult<PublishEventResponseDto>.Fail("SCHEMA_VALIDATION_FAILED", string.Join(" | ", errors));

        var now = DateTime.UtcNow;
        var published = new PublishedEvent
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ApplicationId = applicationId,
            EventDefinitionId = eventDef.Id,
            EventType = eventDef.EventType,
            EventVersion = eventDef.Version,
            IdempotencyKey = idempotencyKey,
            CorrelationId = string.IsNullOrWhiteSpace(req.CorrelationId) ? Guid.NewGuid().ToString("N") : req.CorrelationId.Trim(),
            ActorUserId = actorUserId,
            PayloadJson = req.Payload.GetRawText(),
            Status = NotifyConstants.JobStatuses.Pending,
            PublishedAt = now
        };

        var outbox = new OutboxEvent
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PublishedEventId = published.Id,
            Status = NotifyConstants.JobStatuses.Pending,
            AttemptCount = 0,
            MaxAttempts = 5,
            NextAttemptAt = now,
            CreatedAt = now
        };

        var (savedEvt, savedOutbox) = await repo.AddPublishedEventWithOutboxAsync(published, outbox, ct);
        return NotifyResult<PublishEventResponseDto>.Ok(new PublishEventResponseDto(
            savedEvt.Id,
            savedOutbox.Id,
            savedEvt.EventType,
            savedEvt.EventVersion,
            Deduplicated: false,
            savedEvt.PublishedAt));
    }
}

public sealed class OutboxProcessingService
{
    private readonly INotifyRepository repo;

    public OutboxProcessingService(INotifyRepository repo) => this.repo = repo;

    public async Task<int> ProcessBatchAsync(int batchSize, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var items = await repo.ClaimPendingOutboxAsync(batchSize, now, ct);
        var processed = 0;

        foreach (var outbox in items)
        {
            try
            {
                await ProcessSingleOutboxAsync(outbox, ct);
                outbox.Status = NotifyConstants.JobStatuses.Succeeded;
                outbox.ProcessedAt = DateTime.UtcNow;
                outbox.LastError = null;
                await repo.UpdateOutboxAsync(outbox, ct);
                processed++;
            }
            catch (Exception ex)
            {
                outbox.AttemptCount++;
                outbox.LastError = ex.Message;
                if (outbox.AttemptCount >= outbox.MaxAttempts)
                {
                    outbox.Status = NotifyConstants.JobStatuses.Failed;
                }
                else
                {
                    outbox.Status = NotifyConstants.JobStatuses.Retrying;
                    outbox.NextAttemptAt = DateTime.UtcNow.AddSeconds(Math.Pow(2, outbox.AttemptCount) * 5);
                }
                await repo.UpdateOutboxAsync(outbox, ct);
            }
        }

        return processed;
    }

    private async Task ProcessSingleOutboxAsync(OutboxEvent outbox, CancellationToken ct)
    {
        var evt = await repo.GetPublishedEventByIdAsync(outbox.PublishedEventId, ct);
        if (evt is null) return;

        var evtDef = await repo.GetEventDefinitionAsync(evt.TenantId, evt.EventDefinitionId, ct);
        var payload = NotifyJson.ParseOrEmptyObject(evt.PayloadJson);
        var activeRules = await repo.ListRulesAsync(evt.TenantId, evt.EventDefinitionId, NotifyConstants.RuleStatuses.Active, ct);

        foreach (var rule in activeRules.OrderBy(r => r.Priority))
        {
            var conditions = NotifyJson.DeserializeOrDefault<RuleConditionSpec[]>(rule.ConditionsJson, []);
            if (!RuleConditionEvaluator.EvaluateAll(conditions, payload))
                continue;

            var targets = NotifyJson.DeserializeOrDefault<RuleTargetSpec[]>(rule.TargetsJson, []);
            var actions = NotifyJson.DeserializeOrDefault<RuleActionSpec[]>(rule.ActionsJson, []);

            var actionIdx = 0;
            foreach (var action in actions)
            {
                actionIdx++;
                NotificationTemplate? tpl = null;
                if (action.TemplateId.HasValue)
                    tpl = await repo.GetTemplateAsync(evt.TenantId, action.TemplateId.Value, ct);

                var actionType = action.ActionType.Trim().ToUpperInvariant();
                var titleTpl = action.TitleTemplate ?? tpl?.TitleTemplate ?? evtDef?.DisplayName ?? evt.EventType;
                var subjectTpl = action.SubjectTemplate ?? tpl?.SubjectTemplate ?? titleTpl;
                var bodyTpl = action.BodyTemplate ?? tpl?.BodyTemplate ?? $"Event {evt.EventType} received.";

                var targetIdx = 0;
                foreach (var target in targets)
                {
                    targetIdx++;
                    var resolvedTarget = TemplateRenderer.Render(target.Value, payload).Trim();
                    if (string.IsNullOrWhiteSpace(resolvedTarget)) continue;

                    var resolvedEmail = string.IsNullOrWhiteSpace(target.Email)
                        ? null
                        : TemplateRenderer.Render(target.Email, payload).Trim();

                    var jobPayload = new
                    {
                        eventId = evt.Id,
                        eventType = evt.EventType,
                        eventVersion = evt.EventVersion,
                        category = evtDef?.Category ?? "GENERAL",
                        severity = string.IsNullOrWhiteSpace(action.Severity) ? "INFO" : action.Severity.Trim().ToUpperInvariant(),
                        title = TemplateRenderer.Render(titleTpl, payload),
                        subject = TemplateRenderer.Render(subjectTpl, payload),
                        body = TemplateRenderer.Render(bodyTpl, payload),
                        htmlBody = TemplateRenderer.Render(bodyTpl, payload, htmlEncode: true),
                        actionUrl = string.IsNullOrWhiteSpace(action.ActionUrlTemplate) ? null : TemplateRenderer.Render(action.ActionUrlTemplate, payload),
                        refreshKey = action.RefreshKey,
                        rawEventPayload = payload
                    };

                    var job = new DeliveryJob
                    {
                        Id = Guid.NewGuid(),
                        TenantId = evt.TenantId,
                        PublishedEventId = evt.Id,
                        RuleId = rule.Id,
                        ConnectionId = action.ConnectionId,
                        TemplateId = action.TemplateId,
                        IdempotencyKey = $"{evt.Id:N}:{rule.Id:N}:{actionIdx}:{targetIdx}:{actionType}:{resolvedTarget}",
                        ActionType = actionType,
                        TargetType = target.TargetType.Trim().ToUpperInvariant(),
                        TargetValue = resolvedTarget,
                        RecipientEmail = resolvedEmail,
                        PayloadJson = JsonSerializer.Serialize(jobPayload, NotifyJson.Options),
                        Status = NotifyConstants.JobStatuses.Pending,
                        AttemptCount = 0,
                        MaxAttempts = 5,
                        NextAttemptAt = DateTime.UtcNow,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };

                    await repo.TryAddDeliveryJobAsync(job, ct);
                }
            }
        }

        evt.Status = NotifyConstants.JobStatuses.Succeeded;
        evt.ProcessedAt = DateTime.UtcNow;
        await repo.UpdatePublishedEventAsync(evt, ct);
    }
}

public sealed class DeliveryProcessingService
{
    private readonly INotifyRepository repo;
    private readonly ISecretProtector secretProtector;
    private readonly IWebhookDestinationValidator destinationValidator;
    private readonly IWebhookDispatcher webhookDispatcher;
    private readonly IEmailChannelAdapter emailAdapter;
    private readonly IRealtimeDispatcher realtimeDispatcher;

    public DeliveryProcessingService(
        INotifyRepository repo,
        ISecretProtector secretProtector,
        IWebhookDestinationValidator destinationValidator,
        IWebhookDispatcher webhookDispatcher,
        IEmailChannelAdapter emailAdapter,
        IRealtimeDispatcher realtimeDispatcher)
    {
        this.repo = repo;
        this.secretProtector = secretProtector;
        this.destinationValidator = destinationValidator;
        this.webhookDispatcher = webhookDispatcher;
        this.emailAdapter = emailAdapter;
        this.realtimeDispatcher = realtimeDispatcher;
    }

    public async Task<int> ProcessDueJobsAsync(int batchSize, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var jobs = await repo.ClaimDueDeliveryJobsAsync(batchSize, now, ct);
        var handled = 0;

        foreach (var job in jobs)
        {
            await ExecuteJobAsync(job, ct);
            handled++;
        }

        return handled;
    }

    private async Task ExecuteJobAsync(DeliveryJob job, CancellationToken ct)
    {
        var doc = NotifyJson.ParseOrEmptyObject(job.PayloadJson);
        var eventType = GetStr(doc, "eventType") ?? "notification.event";
        var category = GetStr(doc, "category") ?? "GENERAL";
        var severity = GetStr(doc, "severity") ?? "INFO";
        var title = GetStr(doc, "title") ?? eventType;
        var subject = GetStr(doc, "subject") ?? title;
        var body = GetStr(doc, "body") ?? string.Empty;
        var htmlBody = GetStr(doc, "htmlBody") ?? body;
        var actionUrl = GetStr(doc, "actionUrl");
        var refreshKey = GetStr(doc, "refreshKey");

        // Respect per-user notification preferences & quiet hours when targeting a specific user
        if (string.Equals(job.TargetType, NotifyConstants.TargetTypes.User, StringComparison.OrdinalIgnoreCase))
        {
            var pref = await repo.GetUserPreferenceAsync(job.TenantId, job.TargetValue, ct);
            if (QuietHoursEvaluator.IsSuppressed(pref, job.ActionType, category, DateTime.UtcNow))
            {
                job.Status = NotifyConstants.JobStatuses.Suppressed;
                job.LastError = "Suppressed by user channel preference or quiet hours.";
                job.CompletedAt = DateTime.UtcNow;
                job.UpdatedAt = DateTime.UtcNow;
                await repo.UpdateDeliveryJobAsync(job, ct);
                return;
            }
        }

        try
        {
            if (job.ActionType == NotifyConstants.ActionTypes.Webhook)
            {
                await ExecuteWebhookAsync(job, eventType, ct);
            }
            else if (job.ActionType == NotifyConstants.ActionTypes.Email)
            {
                await ExecuteEmailAsync(job, subject, body, htmlBody, ct);
            }
            else if (NotifyConstants.ActionTypes.Realtime.Contains(job.ActionType))
            {
                await ExecuteRealtimeOrInboxAsync(job, eventType, category, severity, title, body, actionUrl, refreshKey, ct);
            }
            else
            {
                MarkPermanentFailure(job, null, $"Unsupported action type '{job.ActionType}'.");
                await repo.UpdateDeliveryJobAsync(job, ct);
            }
        }
        catch (Exception ex)
        {
            ScheduleRetryOrFail(job, null, ex.Message);
            await repo.UpdateDeliveryJobAsync(job, ct);
        }
    }

    private async Task ExecuteWebhookAsync(DeliveryJob job, string eventType, CancellationToken ct)
    {
        if (!job.ConnectionId.HasValue)
        {
            MarkPermanentFailure(job, null, "Webhook action requires an approved webhook connection.");
            await repo.UpdateDeliveryJobAsync(job, ct);
            return;
        }

        var conn = await repo.GetConnectionAsync(job.TenantId, job.ConnectionId.Value, ct);
        if (conn is null || conn.Status != "ACTIVE" || !conn.IsApproved || conn.ChannelType != NotifyConstants.ChannelTypes.Webhook)
        {
            MarkPermanentFailure(job, null, "Webhook connection is missing, inactive, or unapproved.");
            await repo.UpdateDeliveryJobAsync(job, ct);
            return;
        }

        var destValidation = await destinationValidator.ValidateAsync(conn.EndpointUrl ?? string.Empty, ct);
        if (!destValidation.Succeeded)
        {
            MarkPermanentFailure(job, null, destValidation.ErrorMessage ?? "Webhook destination blocked by SSRF policy.");
            await repo.UpdateDeliveryJobAsync(job, ct);
            return;
        }

        if (string.IsNullOrWhiteSpace(conn.EncryptedSecret))
        {
            MarkPermanentFailure(job, null, "Webhook signing secret is not configured.");
            await repo.UpdateDeliveryJobAsync(job, ct);
            return;
        }

        var secret = secretProtector.Unprotect(conn.EncryptedSecret);
        var result = await webhookDispatcher.DispatchAsync(
            destValidation.Data!,
            secret,
            job.PublishedEventId,
            job.Id,
            eventType,
            job.PayloadJson,
            ct);

        if (result.Succeeded)
        {
            job.Status = NotifyConstants.JobStatuses.Succeeded;
            job.LastStatusCode = result.StatusCode;
            job.LastError = null;
            job.ProviderMessageId = result.ProviderMessageId;
            job.CompletedAt = DateTime.UtcNow;
            job.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            ScheduleRetryOrFail(job, result.StatusCode, result.ErrorMessage ?? "Webhook delivery failed.");
        }

        await repo.UpdateDeliveryJobAsync(job, ct);
    }

    private async Task ExecuteEmailAsync(DeliveryJob job, string subject, string textBody, string htmlBody, CancellationToken ct)
    {
        var recipient = !string.IsNullOrWhiteSpace(job.RecipientEmail)
            ? job.RecipientEmail
            : (job.TargetValue.Contains('@') ? job.TargetValue : null);

        if (string.IsNullOrWhiteSpace(recipient))
        {
            MarkPermanentFailure(job, null, "Email action requires a valid recipient email address.");
            await repo.UpdateDeliveryJobAsync(job, ct);
            return;
        }

        string? host = null;
        int? port = null;
        bool? enableSsl = null;
        string? userName = null;
        string? password = null;
        string? from = null;

        if (job.ConnectionId.HasValue)
        {
            var conn = await repo.GetConnectionAsync(job.TenantId, job.ConnectionId.Value, ct);
            if (conn is null || conn.Status != "ACTIVE")
            {
                MarkPermanentFailure(job, null, "Email connection is missing or inactive.");
                await repo.UpdateDeliveryJobAsync(job, ct);
                return;
            }
            if (NotifyConstants.ChannelTypes.ComingSoon.Contains(conn.ChannelType))
            {
                MarkPermanentFailure(job, null, $"Channel '{conn.ChannelType}' is Coming Soon and cannot deliver messages.");
                await repo.UpdateDeliveryJobAsync(job, ct);
                return;
            }

            var cfg = NotifyJson.ParseOrEmptyObject(conn.ConfigJson);
            host = GetStr(cfg, "host");
            if (cfg.TryGetProperty("port", out var portProp) && portProp.TryGetInt32(out var parsedPort)) port = parsedPort;
            if (cfg.TryGetProperty("enableSsl", out var sslProp) && sslProp.ValueKind is JsonValueKind.True or JsonValueKind.False) enableSsl = sslProp.GetBoolean();
            userName = GetStr(cfg, "userName");
            from = GetStr(cfg, "from");
            if (!string.IsNullOrWhiteSpace(conn.EncryptedSecret))
                password = secretProtector.Unprotect(conn.EncryptedSecret);
        }

        var result = await emailAdapter.SendAsync(new EmailDispatchRequest(
            recipient, subject, textBody, htmlBody, host, port, enableSsl, userName, password, from), ct);

        if (result.Succeeded)
        {
            job.Status = NotifyConstants.JobStatuses.Succeeded;
            job.ProviderMessageId = result.ProviderMessageId;
            job.LastError = null;
            job.CompletedAt = DateTime.UtcNow;
            job.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            ScheduleRetryOrFail(job, null, result.ErrorMessage ?? "SMTP delivery failed.");
        }

        await repo.UpdateDeliveryJobAsync(job, ct);
    }

    private async Task ExecuteRealtimeOrInboxAsync(
        DeliveryJob job,
        string eventType,
        string category,
        string severity,
        string title,
        string body,
        string? actionUrl,
        string? refreshKey,
        CancellationToken ct)
    {
        Guid? inboxId = null;

        // Durable storage FIRST for INBOX notifications (SignalR is live delivery, never durable storage)
        if (job.ActionType == NotifyConstants.ActionTypes.Inbox)
        {
            var inbox = await repo.UpsertInboxNotificationAsync(new InboxNotification
            {
                Id = Guid.NewGuid(),
                TenantId = job.TenantId,
                UserId = job.TargetValue,
                PublishedEventId = job.PublishedEventId,
                DeliveryJobId = job.Id,
                EventType = eventType,
                Category = category,
                Severity = severity,
                Title = title,
                Body = body,
                ActionUrl = actionUrl,
                MetadataJson = job.PayloadJson,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            }, ct);
            inboxId = inbox.Id;
        }

        // Best-effort live push via SignalR; offline users recover via durable inbox sync
        var dispatched = await realtimeDispatcher.DispatchAsync(new RealtimeDispatchMessage(
            job.TenantId,
            job.PublishedEventId,
            job.Id,
            inboxId,
            job.ActionType,
            job.TargetType,
            job.TargetValue,
            eventType,
            category,
            severity,
            title,
            body,
            actionUrl,
            refreshKey,
            DateTime.UtcNow), ct);

        job.Status = NotifyConstants.JobStatuses.Succeeded;
        job.LastError = dispatched ? null : "Persisted durably; live SignalR push unavailable (client will resync on reconnect).";
        job.CompletedAt = DateTime.UtcNow;
        job.UpdatedAt = DateTime.UtcNow;
        await repo.UpdateDeliveryJobAsync(job, ct);
    }

    private static void ScheduleRetryOrFail(DeliveryJob job, int? statusCode, string error)
    {
        job.AttemptCount++;
        job.LastStatusCode = statusCode;
        job.LastError = error;
        job.UpdatedAt = DateTime.UtcNow;

        if (job.AttemptCount >= job.MaxAttempts)
        {
            job.Status = NotifyConstants.JobStatuses.Failed;
            job.CompletedAt = DateTime.UtcNow;
        }
        else
        {
            job.Status = NotifyConstants.JobStatuses.Retrying;
            var backoffSeconds = Math.Min(300, Math.Pow(2, job.AttemptCount) * 5);
            job.NextAttemptAt = DateTime.UtcNow.AddSeconds(backoffSeconds);
        }
    }

    private static void MarkPermanentFailure(DeliveryJob job, int? statusCode, string error)
    {
        job.AttemptCount = Math.Max(1, job.AttemptCount + 1);
        job.LastStatusCode = statusCode;
        job.LastError = error;
        job.Status = NotifyConstants.JobStatuses.Failed;
        job.CompletedAt = DateTime.UtcNow;
        job.UpdatedAt = DateTime.UtcNow;
    }

    private static string? GetStr(JsonElement obj, string prop)
        => obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;
}
