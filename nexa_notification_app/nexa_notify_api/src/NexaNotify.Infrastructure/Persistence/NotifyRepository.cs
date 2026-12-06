using Microsoft.EntityFrameworkCore;
using NexaNotify.Application.Abstractions;
using NexaNotify.Application.Contracts;
using NexaNotify.Domain.Constants;
using NexaNotify.Domain.Entities;

namespace NexaNotify.Infrastructure.Persistence;

public sealed class NotifyRepository : INotifyRepository
{
    private readonly NotifyDbContext db;

    public NotifyRepository(NotifyDbContext db) => this.db = db;

    private static DateTime Unspec(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value;
        return DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
    }

    private static DateTime? Unspec(DateTime? value) => value.HasValue ? Unspec(value.Value) : null;

    public async Task<IReadOnlyCollection<NotifyApplication>> ListApplicationsAsync(string tenantId, CancellationToken ct)
        => await db.Applications.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Name).ToListAsync(ct);

    public Task<NotifyApplication?> GetApplicationAsync(string tenantId, Guid id, CancellationToken ct)
        => db.Applications.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);

    public Task<NotifyApplication?> GetApplicationByCodeAsync(string tenantId, string code, CancellationToken ct)
        => db.Applications.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Code == code, ct);

    public async Task AddApplicationAsync(NotifyApplication app, CancellationToken ct)
    {
        app.CreatedAt = Unspec(app.CreatedAt);
        app.UpdatedAt = Unspec(app.UpdatedAt);
        db.Applications.Add(app);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateApplicationAsync(NotifyApplication app, CancellationToken ct)
    {
        app.UpdatedAt = Unspec(app.UpdatedAt);
        db.Applications.Update(app);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyCollection<ApiCredential>> ListCredentialsAsync(string tenantId, Guid applicationId, CancellationToken ct)
        => await db.ApiCredentials.AsNoTracking().Where(x => x.TenantId == tenantId && x.ApplicationId == applicationId).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);

    public async Task AddCredentialAsync(ApiCredential credential, CancellationToken ct)
    {
        credential.CreatedAt = Unspec(credential.CreatedAt);
        credential.ExpiresAt = Unspec(credential.ExpiresAt);
        credential.LastUsedAt = Unspec(credential.LastUsedAt);
        credential.RevokedAt = Unspec(credential.RevokedAt);
        db.ApiCredentials.Add(credential);
        await db.SaveChangesAsync(ct);
    }

    public Task<ApiCredential?> GetCredentialAsync(string tenantId, Guid applicationId, Guid credentialId, CancellationToken ct)
        => db.ApiCredentials.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.ApplicationId == applicationId && x.Id == credentialId, ct);

    public Task<ApiCredential?> FindActiveCredentialByPrefixAsync(string prefix, CancellationToken ct)
        => db.ApiCredentials.SingleOrDefaultAsync(x => x.KeyPrefix == prefix && x.Status == "ACTIVE" && x.RevokedAt == null, ct);

    public async Task UpdateCredentialAsync(ApiCredential credential, CancellationToken ct)
    {
        credential.ExpiresAt = Unspec(credential.ExpiresAt);
        credential.LastUsedAt = Unspec(credential.LastUsedAt);
        credential.RevokedAt = Unspec(credential.RevokedAt);
        db.ApiCredentials.Update(credential);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyCollection<EventDefinition>> ListEventDefinitionsAsync(string tenantId, Guid? applicationId, CancellationToken ct)
    {
        var q = db.EventDefinitions.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (applicationId.HasValue) q = q.Where(x => x.ApplicationId == applicationId.Value);
        return await q.OrderBy(x => x.EventType).ThenByDescending(x => x.Version).ToListAsync(ct);
    }

    public Task<EventDefinition?> GetEventDefinitionAsync(string tenantId, Guid id, CancellationToken ct)
        => db.EventDefinitions.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);

    public async Task<EventDefinition?> FindEventDefinitionAsync(string tenantId, Guid applicationId, string eventType, string? version, CancellationToken ct)
    {
        var q = db.EventDefinitions.AsNoTracking().Where(x => x.TenantId == tenantId && x.ApplicationId == applicationId && x.EventType == eventType);
        if (!string.IsNullOrWhiteSpace(version))
            return await q.SingleOrDefaultAsync(x => x.Version == version, ct);
        return await q.Where(x => x.Status == "ACTIVE").OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    }

    public async Task AddEventDefinitionAsync(EventDefinition definition, CancellationToken ct)
    {
        definition.CreatedAt = Unspec(definition.CreatedAt);
        definition.UpdatedAt = Unspec(definition.UpdatedAt);
        db.EventDefinitions.Add(definition);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateEventDefinitionAsync(EventDefinition definition, CancellationToken ct)
    {
        definition.UpdatedAt = Unspec(definition.UpdatedAt);
        db.EventDefinitions.Update(definition);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyCollection<NotifyConnection>> ListConnectionsAsync(string tenantId, CancellationToken ct)
        => await db.Connections.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Name).ToListAsync(ct);

    public Task<NotifyConnection?> GetConnectionAsync(string tenantId, Guid id, CancellationToken ct)
        => db.Connections.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);

    public async Task AddConnectionAsync(NotifyConnection connection, CancellationToken ct)
    {
        connection.CreatedAt = Unspec(connection.CreatedAt);
        connection.UpdatedAt = Unspec(connection.UpdatedAt);
        db.Connections.Add(connection);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateConnectionAsync(NotifyConnection connection, CancellationToken ct)
    {
        connection.UpdatedAt = Unspec(connection.UpdatedAt);
        db.Connections.Update(connection);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyCollection<NotificationTemplate>> ListTemplatesAsync(string tenantId, CancellationToken ct)
        => await db.Templates.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Name).ToListAsync(ct);

    public Task<NotificationTemplate?> GetTemplateAsync(string tenantId, Guid id, CancellationToken ct)
        => db.Templates.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);

    public Task<NotificationTemplate?> GetTemplateByCodeAsync(string tenantId, string code, CancellationToken ct)
        => db.Templates.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Code == code, ct);

    public async Task AddTemplateAsync(NotificationTemplate template, CancellationToken ct)
    {
        template.CreatedAt = Unspec(template.CreatedAt);
        template.UpdatedAt = Unspec(template.UpdatedAt);
        db.Templates.Add(template);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateTemplateAsync(NotificationTemplate template, CancellationToken ct)
    {
        template.UpdatedAt = Unspec(template.UpdatedAt);
        db.Templates.Update(template);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyCollection<NotificationRule>> ListRulesAsync(string tenantId, Guid? eventDefinitionId, string? status, CancellationToken ct)
    {
        var q = db.NotificationRules.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (eventDefinitionId.HasValue) q = q.Where(x => x.EventDefinitionId == eventDefinitionId.Value);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status.Trim().ToUpperInvariant());
        return await q.OrderBy(x => x.Priority).ThenByDescending(x => x.CreatedAt).ToListAsync(ct);
    }

    public Task<NotificationRule?> GetRuleAsync(string tenantId, Guid id, CancellationToken ct)
        => db.NotificationRules.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);

    public async Task AddRuleAsync(NotificationRule rule, CancellationToken ct)
    {
        rule.CreatedAt = Unspec(rule.CreatedAt);
        rule.UpdatedAt = Unspec(rule.UpdatedAt);
        db.NotificationRules.Add(rule);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateRuleAsync(NotificationRule rule, CancellationToken ct)
    {
        rule.UpdatedAt = Unspec(rule.UpdatedAt);
        db.NotificationRules.Update(rule);
        await db.SaveChangesAsync(ct);
    }

    public Task<PublishedEvent?> FindPublishedEventByIdempotencyKeyAsync(string tenantId, Guid applicationId, string idempotencyKey, CancellationToken ct)
        => db.PublishedEvents.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.ApplicationId == applicationId && x.IdempotencyKey == idempotencyKey, ct);

    public Task<OutboxEvent?> GetOutboxByPublishedEventIdAsync(Guid publishedEventId, CancellationToken ct)
        => db.OutboxEvents.AsNoTracking().FirstOrDefaultAsync(x => x.PublishedEventId == publishedEventId, ct);

    public async Task<(PublishedEvent Event, OutboxEvent Outbox)> AddPublishedEventWithOutboxAsync(PublishedEvent evt, OutboxEvent outbox, CancellationToken ct)
    {
        evt.PublishedAt = Unspec(evt.PublishedAt);
        evt.ProcessedAt = Unspec(evt.ProcessedAt);
        outbox.NextAttemptAt = Unspec(outbox.NextAttemptAt);
        outbox.CreatedAt = Unspec(outbox.CreatedAt);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.PublishedEvents.Add(evt);
        db.OutboxEvents.Add(outbox);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (evt, outbox);
    }

    public Task<PublishedEvent?> GetPublishedEventByIdAsync(Guid publishedEventId, CancellationToken ct)
        => db.PublishedEvents.SingleOrDefaultAsync(x => x.Id == publishedEventId, ct);

    public async Task UpdatePublishedEventAsync(PublishedEvent evt, CancellationToken ct)
    {
        evt.ProcessedAt = Unspec(evt.ProcessedAt);
        db.PublishedEvents.Update(evt);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyCollection<OutboxEvent>> ClaimPendingOutboxAsync(int batchSize, DateTime utcNow, CancellationToken ct)
    {
        var now = Unspec(utcNow);
        var lockUntil = Unspec(utcNow.AddMinutes(2));
        var candidates = await db.OutboxEvents
            .Where(x => (x.Status == NotifyConstants.JobStatuses.Pending || x.Status == NotifyConstants.JobStatuses.Retrying)
                        && x.NextAttemptAt <= now
                        && (x.LockedUntil == null || x.LockedUntil <= now))
            .OrderBy(x => x.NextAttemptAt)
            .Take(batchSize)
            .ToListAsync(ct);

        foreach (var item in candidates)
        {
            item.Status = NotifyConstants.JobStatuses.Processing;
            item.LockedUntil = lockUntil;
        }
        if (candidates.Count > 0)
            await db.SaveChangesAsync(ct);

        return candidates;
    }

    public async Task UpdateOutboxAsync(OutboxEvent outbox, CancellationToken ct)
    {
        outbox.NextAttemptAt = Unspec(outbox.NextAttemptAt);
        outbox.ProcessedAt = Unspec(outbox.ProcessedAt);
        outbox.LockedUntil = null;
        db.OutboxEvents.Update(outbox);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> TryAddDeliveryJobAsync(DeliveryJob job, CancellationToken ct)
    {
        var exists = await db.DeliveryJobs.AsNoTracking().AnyAsync(x => x.IdempotencyKey == job.IdempotencyKey, ct);
        if (exists) return false;

        job.NextAttemptAt = Unspec(job.NextAttemptAt);
        job.CreatedAt = Unspec(job.CreatedAt);
        job.UpdatedAt = Unspec(job.UpdatedAt);
        job.CompletedAt = Unspec(job.CompletedAt);
        db.DeliveryJobs.Add(job);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyCollection<DeliveryJob>> ClaimDueDeliveryJobsAsync(int batchSize, DateTime utcNow, CancellationToken ct)
    {
        var now = Unspec(utcNow);
        var jobs = await db.DeliveryJobs
            .Where(x => (x.Status == NotifyConstants.JobStatuses.Pending || x.Status == NotifyConstants.JobStatuses.Retrying)
                        && x.NextAttemptAt <= now)
            .OrderBy(x => x.NextAttemptAt)
            .Take(batchSize)
            .ToListAsync(ct);

        foreach (var job in jobs)
        {
            job.Status = NotifyConstants.JobStatuses.Processing;
            job.UpdatedAt = now;
        }
        if (jobs.Count > 0)
            await db.SaveChangesAsync(ct);
        return jobs;
    }

    public Task<DeliveryJob?> GetDeliveryJobAsync(string tenantId, Guid id, CancellationToken ct)
        => db.DeliveryJobs.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);

    public async Task<IReadOnlyCollection<DeliveryJob>> ListDeliveryJobsAsync(string tenantId, string? status, string? actionType, int limit, CancellationToken ct)
    {
        var q = db.DeliveryJobs.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(actionType)) q = q.Where(x => x.ActionType == actionType.Trim().ToUpperInvariant());
        return await q.OrderByDescending(x => x.CreatedAt).Take(limit).ToListAsync(ct);
    }

    public async Task UpdateDeliveryJobAsync(DeliveryJob job, CancellationToken ct)
    {
        job.NextAttemptAt = Unspec(job.NextAttemptAt);
        job.UpdatedAt = Unspec(job.UpdatedAt);
        job.CompletedAt = Unspec(job.CompletedAt);
        db.DeliveryJobs.Update(job);
        await db.SaveChangesAsync(ct);
    }

    public async Task<InboxNotification> UpsertInboxNotificationAsync(InboxNotification notification, CancellationToken ct)
    {
        var existing = await db.InboxNotifications.SingleOrDefaultAsync(
            x => x.DeliveryJobId == notification.DeliveryJobId && x.UserId == notification.UserId, ct);
        if (existing is not null)
            return existing;

        notification.CreatedAt = Unspec(notification.CreatedAt);
        notification.ReadAt = Unspec(notification.ReadAt);
        notification.AcknowledgedAt = Unspec(notification.AcknowledgedAt);
        db.InboxNotifications.Add(notification);
        await db.SaveChangesAsync(ct);
        return notification;
    }

    public async Task<(IReadOnlyCollection<InboxNotification> Items, int UnreadCount, int TotalCount)> ListInboxAsync(
        string tenantId, string userId, bool unreadOnly, DateTime? sinceUtc, int limit, CancellationToken ct)
    {
        var baseQuery = db.InboxNotifications.AsNoTracking().Where(x => x.TenantId == tenantId && x.UserId == userId);
        var unreadCount = await baseQuery.CountAsync(x => !x.IsRead, ct);
        var totalCount = await baseQuery.CountAsync(ct);

        var filtered = baseQuery;
        if (unreadOnly) filtered = filtered.Where(x => !x.IsRead);
        if (sinceUtc.HasValue)
        {
            var since = Unspec(sinceUtc.Value);
            filtered = filtered.Where(x => x.CreatedAt >= since);
        }

        var items = await filtered.OrderByDescending(x => x.CreatedAt).Take(limit).ToListAsync(ct);
        return (items, unreadCount, totalCount);
    }

    public async Task<InboxNotification?> MarkInboxReadAsync(string tenantId, string userId, Guid notificationId, DateTime utcNow, CancellationToken ct)
    {
        var row = await db.InboxNotifications.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == userId && x.Id == notificationId, ct);
        if (row is null) return null;
        row.IsRead = true;
        row.ReadAt ??= Unspec(utcNow);
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task<InboxNotification?> MarkInboxAcknowledgedAsync(string tenantId, string userId, Guid notificationId, DateTime utcNow, CancellationToken ct)
    {
        var row = await db.InboxNotifications.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == userId && x.Id == notificationId, ct);
        if (row is null) return null;
        row.IsRead = true;
        row.ReadAt ??= Unspec(utcNow);
        row.AcknowledgedAt ??= Unspec(utcNow);
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task<int> MarkAllInboxReadAsync(string tenantId, string userId, DateTime utcNow, CancellationToken ct)
    {
        var unread = await db.InboxNotifications.Where(x => x.TenantId == tenantId && x.UserId == userId && !x.IsRead).ToListAsync(ct);
        var now = Unspec(utcNow);
        foreach (var item in unread)
        {
            item.IsRead = true;
            item.ReadAt = now;
        }
        if (unread.Count > 0) await db.SaveChangesAsync(ct);
        return unread.Count;
    }

    public Task<UserPreference?> GetUserPreferenceAsync(string tenantId, string userId, CancellationToken ct)
        => db.UserPreferences.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == userId, ct);

    public async Task<UserPreference> UpsertUserPreferenceAsync(UserPreference preference, CancellationToken ct)
    {
        var existing = await db.UserPreferences.SingleOrDefaultAsync(x => x.TenantId == preference.TenantId && x.UserId == preference.UserId, ct);
        var now = Unspec(preference.UpdatedAt);
        if (existing is null)
        {
            preference.UpdatedAt = now;
            db.UserPreferences.Add(preference);
            await db.SaveChangesAsync(ct);
            return preference;
        }

        existing.InAppEnabled = preference.InAppEnabled;
        existing.EmailEnabled = preference.EmailEnabled;
        existing.ToastEnabled = preference.ToastEnabled;
        existing.QuietHoursEnabled = preference.QuietHoursEnabled;
        existing.QuietHoursStart = preference.QuietHoursStart;
        existing.QuietHoursEnd = preference.QuietHoursEnd;
        existing.TimeZoneId = preference.TimeZoneId;
        existing.MutedCategoriesJson = preference.MutedCategoriesJson;
        existing.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return existing;
    }

    public async Task AddAuditLogAsync(NotifyAuditLog log, CancellationToken ct)
    {
        log.CreatedAt = Unspec(log.CreatedAt);
        db.AuditLogs.Add(log);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyCollection<NotifyAuditLog>> ListAuditLogsAsync(string tenantId, int limit, CancellationToken ct)
        => await db.AuditLogs.AsNoTracking().Where(x => x.TenantId == tenantId).OrderByDescending(x => x.CreatedAt).Take(limit).ToListAsync(ct);

    public async Task<UsageSummaryDto> GetUsageSummaryAsync(string tenantId, DateTime sinceUtc, CancellationToken ct)
    {
        var since = Unspec(sinceUtc);
        var apps = await db.Applications.AsNoTracking().CountAsync(x => x.TenantId == tenantId, ct);
        var events = await db.EventDefinitions.AsNoTracking().CountAsync(x => x.TenantId == tenantId, ct);
        var activeRules = await db.NotificationRules.AsNoTracking().CountAsync(x => x.TenantId == tenantId && x.Status == NotifyConstants.RuleStatuses.Active, ct);
        var published = await db.PublishedEvents.AsNoTracking().CountAsync(x => x.TenantId == tenantId && x.PublishedAt >= since, ct);
        var recentJobs = await db.DeliveryJobs.AsNoTracking().Where(x => x.TenantId == tenantId && x.CreatedAt >= since)
            .Select(x => new { x.Status, x.ActionType }).ToListAsync(ct);

        var byAction = recentJobs
            .GroupBy(x => x.ActionType)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        return new UsageSummaryDto(
            tenantId,
            apps,
            events,
            activeRules,
            published,
            recentJobs.Count(x => x.Status == NotifyConstants.JobStatuses.Succeeded),
            recentJobs.Count(x => x.Status == NotifyConstants.JobStatuses.Failed),
            recentJobs.Count(x => x.Status == NotifyConstants.JobStatuses.Suppressed),
            recentJobs.Count(x => x.Status is NotifyConstants.JobStatuses.Pending or NotifyConstants.JobStatuses.Retrying or NotifyConstants.JobStatuses.Processing),
            byAction,
            new QuotaStatusDto(100_000, published, HardEnforced: false, "Quota telemetry active; enforcement activates when tenant plans are enabled."),
            new BillingPlaceholderDto(PaidChannelsEnabled: false, CreditBalance: 0m, MonthlySpendingLimit: 0m, Status: "DEFERRED", Note: "Paid channels (SMS, Pager) are Coming Soon; credit ledger and provider-cost reconciliation interfaces are reserved."));
    }
}
