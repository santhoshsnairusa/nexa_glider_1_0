using NexaNotify.Application.Contracts;
using NexaNotify.Domain.Entities;

namespace NexaNotify.Application.Abstractions;

public interface ISecretProtector
{
    string Protect(string plaintext);
    string Unprotect(string ciphertext);
}

public interface IApiKeyHasher
{
    (string PlainTextKey, string KeyPrefix, string KeyHash) GenerateKey();
    string ComputeHash(string plainTextKey);
    string? ExtractPrefix(string plainTextKey);
}

public interface IWebhookSignatureService
{
    string ComputeSignature(string secret, long unixTimestampSeconds, string rawBody);
    bool VerifySignature(string secret, string signatureHeader, string rawBody, TimeSpan? tolerance = null, DateTimeOffset? nowUtc = null);
}

public interface IWebhookDestinationValidator
{
    Task<NotifyResult<Uri>> ValidateAsync(string endpointUrl, CancellationToken cancellationToken = default);
}

public sealed record WebhookDispatchResult(bool Succeeded, int? StatusCode, string? ErrorMessage, string? ProviderMessageId = null);

public interface IWebhookDispatcher
{
    Task<WebhookDispatchResult> DispatchAsync(
        Uri endpointUri,
        string secret,
        Guid eventId,
        Guid deliveryJobId,
        string eventType,
        string rawJsonPayload,
        CancellationToken cancellationToken = default);
}

public sealed record EmailDispatchRequest(
    string ToEmail,
    string Subject,
    string TextBody,
    string HtmlBody,
    string? HostOverride = null,
    int? PortOverride = null,
    bool? EnableSslOverride = null,
    string? UserNameOverride = null,
    string? PasswordOverride = null,
    string? FromOverride = null);

public sealed record EmailDispatchResult(bool Succeeded, string? ErrorMessage, string? ProviderMessageId = null);

public interface IEmailChannelAdapter
{
    Task<EmailDispatchResult> SendAsync(EmailDispatchRequest request, CancellationToken cancellationToken = default);
}

public interface IRealtimeDispatcher
{
    Task<bool> DispatchAsync(RealtimeDispatchMessage message, CancellationToken cancellationToken = default);
}

public interface INotifyRepository
{
    // Applications & credentials
    Task<IReadOnlyCollection<NotifyApplication>> ListApplicationsAsync(string tenantId, CancellationToken ct);
    Task<NotifyApplication?> GetApplicationAsync(string tenantId, Guid id, CancellationToken ct);
    Task<NotifyApplication?> GetApplicationByCodeAsync(string tenantId, string code, CancellationToken ct);
    Task AddApplicationAsync(NotifyApplication app, CancellationToken ct);
    Task UpdateApplicationAsync(NotifyApplication app, CancellationToken ct);

    Task<IReadOnlyCollection<ApiCredential>> ListCredentialsAsync(string tenantId, Guid applicationId, CancellationToken ct);
    Task AddCredentialAsync(ApiCredential credential, CancellationToken ct);
    Task<ApiCredential?> GetCredentialAsync(string tenantId, Guid applicationId, Guid credentialId, CancellationToken ct);
    Task<ApiCredential?> FindActiveCredentialByPrefixAsync(string prefix, CancellationToken ct);
    Task UpdateCredentialAsync(ApiCredential credential, CancellationToken ct);

    // Event catalog
    Task<IReadOnlyCollection<EventDefinition>> ListEventDefinitionsAsync(string tenantId, Guid? applicationId, CancellationToken ct);
    Task<EventDefinition?> GetEventDefinitionAsync(string tenantId, Guid id, CancellationToken ct);
    Task<EventDefinition?> FindEventDefinitionAsync(string tenantId, Guid applicationId, string eventType, string? version, CancellationToken ct);
    Task AddEventDefinitionAsync(EventDefinition definition, CancellationToken ct);
    Task UpdateEventDefinitionAsync(EventDefinition definition, CancellationToken ct);

    // Connections
    Task<IReadOnlyCollection<NotifyConnection>> ListConnectionsAsync(string tenantId, CancellationToken ct);
    Task<NotifyConnection?> GetConnectionAsync(string tenantId, Guid id, CancellationToken ct);
    Task AddConnectionAsync(NotifyConnection connection, CancellationToken ct);
    Task UpdateConnectionAsync(NotifyConnection connection, CancellationToken ct);

    // Templates
    Task<IReadOnlyCollection<NotificationTemplate>> ListTemplatesAsync(string tenantId, CancellationToken ct);
    Task<NotificationTemplate?> GetTemplateAsync(string tenantId, Guid id, CancellationToken ct);
    Task<NotificationTemplate?> GetTemplateByCodeAsync(string tenantId, string code, CancellationToken ct);
    Task AddTemplateAsync(NotificationTemplate template, CancellationToken ct);
    Task UpdateTemplateAsync(NotificationTemplate template, CancellationToken ct);

    // Rules
    Task<IReadOnlyCollection<NotificationRule>> ListRulesAsync(string tenantId, Guid? eventDefinitionId, string? status, CancellationToken ct);
    Task<NotificationRule?> GetRuleAsync(string tenantId, Guid id, CancellationToken ct);
    Task AddRuleAsync(NotificationRule rule, CancellationToken ct);
    Task UpdateRuleAsync(NotificationRule rule, CancellationToken ct);

    // Transactional Event + Outbox
    Task<PublishedEvent?> FindPublishedEventByIdempotencyKeyAsync(string tenantId, Guid applicationId, string idempotencyKey, CancellationToken ct);
    Task<OutboxEvent?> GetOutboxByPublishedEventIdAsync(Guid publishedEventId, CancellationToken ct);
    Task<(PublishedEvent Event, OutboxEvent Outbox)> AddPublishedEventWithOutboxAsync(PublishedEvent evt, OutboxEvent outbox, CancellationToken ct);
    Task<PublishedEvent?> GetPublishedEventByIdAsync(Guid publishedEventId, CancellationToken ct);
    Task UpdatePublishedEventAsync(PublishedEvent evt, CancellationToken ct);

    // Outbox & Delivery jobs
    Task<IReadOnlyCollection<OutboxEvent>> ClaimPendingOutboxAsync(int batchSize, DateTime utcNow, CancellationToken ct);
    Task UpdateOutboxAsync(OutboxEvent outbox, CancellationToken ct);

    Task<bool> TryAddDeliveryJobAsync(DeliveryJob job, CancellationToken ct);
    Task<IReadOnlyCollection<DeliveryJob>> ClaimDueDeliveryJobsAsync(int batchSize, DateTime utcNow, CancellationToken ct);
    Task<DeliveryJob?> GetDeliveryJobAsync(string tenantId, Guid id, CancellationToken ct);
    Task<IReadOnlyCollection<DeliveryJob>> ListDeliveryJobsAsync(string tenantId, string? status, string? actionType, int limit, CancellationToken ct);
    Task UpdateDeliveryJobAsync(DeliveryJob job, CancellationToken ct);

    // Inbox & Preferences
    Task<InboxNotification> UpsertInboxNotificationAsync(InboxNotification notification, CancellationToken ct);
    Task<(IReadOnlyCollection<InboxNotification> Items, int UnreadCount, int TotalCount)> ListInboxAsync(
        string tenantId, string userId, bool unreadOnly, DateTime? sinceUtc, int limit, CancellationToken ct);
    Task<InboxNotification?> MarkInboxReadAsync(string tenantId, string userId, Guid notificationId, DateTime utcNow, CancellationToken ct);
    Task<InboxNotification?> MarkInboxAcknowledgedAsync(string tenantId, string userId, Guid notificationId, DateTime utcNow, CancellationToken ct);
    Task<int> MarkAllInboxReadAsync(string tenantId, string userId, DateTime utcNow, CancellationToken ct);

    Task<UserPreference?> GetUserPreferenceAsync(string tenantId, string userId, CancellationToken ct);
    Task<UserPreference> UpsertUserPreferenceAsync(UserPreference preference, CancellationToken ct);

    // Audit & Usage
    Task AddAuditLogAsync(NotifyAuditLog log, CancellationToken ct);
    Task<IReadOnlyCollection<NotifyAuditLog>> ListAuditLogsAsync(string tenantId, int limit, CancellationToken ct);
    Task<UsageSummaryDto> GetUsageSummaryAsync(string tenantId, DateTime sinceUtc, CancellationToken ct);
}
