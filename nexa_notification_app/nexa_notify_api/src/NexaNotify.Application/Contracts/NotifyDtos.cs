using System.Text.Json;

namespace NexaNotify.Application.Contracts;

public sealed record NotifyResult<T>(T? Data, string? ErrorCode = null, string? ErrorMessage = null)
{
    public bool Succeeded => ErrorCode is null;
    public static NotifyResult<T> Ok(T data) => new(data);
    public static NotifyResult<T> Fail(string code, string message) => new(default, code, message);
}

public sealed record ApplicationCapabilitiesDto(
    IReadOnlyCollection<string> Pages,
    IReadOnlyCollection<string> Components,
    IReadOnlyCollection<string> Resources,
    IReadOnlyCollection<string> SupportedActions);

public sealed record NotifyApplicationDto(
    Guid Id,
    string TenantId,
    string Code,
    string Name,
    string? Description,
    string Status,
    ApplicationCapabilitiesDto Capabilities,
    string CreatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CreateApplicationRequest(
    string Code,
    string Name,
    string? Description,
    ApplicationCapabilitiesDto? Capabilities);

public sealed record UpdateApplicationRequest(
    string? Name,
    string? Description,
    string? Status,
    ApplicationCapabilitiesDto? Capabilities);

public sealed record ApiCredentialDto(
    Guid Id,
    Guid ApplicationId,
    string TenantId,
    string Name,
    string KeyPrefix,
    IReadOnlyCollection<string> Scopes,
    string Status,
    DateTime? ExpiresAt,
    DateTime? LastUsedAt,
    DateTime? RevokedAt,
    DateTime CreatedAt);

public sealed record IssuedApiCredentialDto(
    ApiCredentialDto Credential,
    string PlainTextApiKey);

public sealed record CreateCredentialRequest(
    string Name,
    IReadOnlyCollection<string> Scopes,
    DateTime? ExpiresAt);

public sealed record ValidatedApiKeyContext(
    Guid CredentialId,
    Guid ApplicationId,
    string TenantId,
    IReadOnlyCollection<string> Scopes);

public sealed record EventDefinitionDto(
    Guid Id,
    string TenantId,
    Guid ApplicationId,
    string EventType,
    string Version,
    string DisplayName,
    string? Description,
    string Category,
    JsonElement PayloadSchema,
    JsonElement SamplePayload,
    string Status,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CreateEventDefinitionRequest(
    Guid ApplicationId,
    string EventType,
    string Version,
    string DisplayName,
    string? Description,
    string? Category,
    JsonElement PayloadSchema,
    JsonElement? SamplePayload);

public sealed record UpdateEventDefinitionRequest(
    string? DisplayName,
    string? Description,
    string? Category,
    string? Status,
    JsonElement? PayloadSchema,
    JsonElement? SamplePayload);

public sealed record ConnectionDto(
    Guid Id,
    string TenantId,
    Guid? ApplicationId,
    string Name,
    string ChannelType,
    string? EndpointUrl,
    JsonElement Config,
    bool HasSecret,
    string Status,
    bool IsApproved,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CreateConnectionRequest(
    Guid? ApplicationId,
    string Name,
    string ChannelType,
    string? EndpointUrl,
    JsonElement? Config,
    string? Secret,
    bool? IsApproved);

public sealed record UpdateConnectionRequest(
    string? Name,
    string? EndpointUrl,
    JsonElement? Config,
    string? Secret,
    string? Status,
    bool? IsApproved);

public sealed record TemplateDto(
    Guid Id,
    string TenantId,
    string Code,
    string Name,
    string ChannelType,
    string? SubjectTemplate,
    string? TitleTemplate,
    string BodyTemplate,
    IReadOnlyCollection<string> Variables,
    string Status,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CreateTemplateRequest(
    string Code,
    string Name,
    string ChannelType,
    string? SubjectTemplate,
    string? TitleTemplate,
    string BodyTemplate,
    IReadOnlyCollection<string>? Variables);

public sealed record UpdateTemplateRequest(
    string? Name,
    string? SubjectTemplate,
    string? TitleTemplate,
    string? BodyTemplate,
    IReadOnlyCollection<string>? Variables,
    string? Status);

public sealed record PreviewTemplateRequest(
    string? SubjectTemplate,
    string? TitleTemplate,
    string BodyTemplate,
    string ChannelType,
    JsonElement SamplePayload);

public sealed record RenderedTemplateDto(
    string? Subject,
    string? Title,
    string Body);

public sealed record RuleConditionSpec(
    string Field,
    string Operator,
    JsonElement? Value);

public sealed record RuleTargetSpec(
    string TargetType,
    string Value,
    string? Email = null);

public sealed record RuleActionSpec(
    string ActionType,
    Guid? TemplateId = null,
    Guid? ConnectionId = null,
    string? TitleTemplate = null,
    string? BodyTemplate = null,
    string? SubjectTemplate = null,
    string? Severity = null,
    string? ActionUrlTemplate = null,
    string? RefreshKey = null);

public sealed record NotificationRuleDto(
    Guid Id,
    string TenantId,
    Guid ApplicationId,
    Guid EventDefinitionId,
    string Name,
    string? Description,
    string Status,
    int Priority,
    IReadOnlyCollection<RuleConditionSpec> Conditions,
    IReadOnlyCollection<RuleTargetSpec> Targets,
    IReadOnlyCollection<RuleActionSpec> Actions,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CreateRuleRequest(
    Guid ApplicationId,
    Guid EventDefinitionId,
    string Name,
    string? Description,
    string? Status,
    int? Priority,
    IReadOnlyCollection<RuleConditionSpec>? Conditions,
    IReadOnlyCollection<RuleTargetSpec> Targets,
    IReadOnlyCollection<RuleActionSpec> Actions);

public sealed record UpdateRuleRequest(
    string? Name,
    string? Description,
    string? Status,
    int? Priority,
    IReadOnlyCollection<RuleConditionSpec>? Conditions,
    IReadOnlyCollection<RuleTargetSpec>? Targets,
    IReadOnlyCollection<RuleActionSpec>? Actions);

public sealed record TestRuleRequest(JsonElement SamplePayload);

public sealed record RuleTestPreviewDto(
    bool Matched,
    IReadOnlyCollection<string> SchemaErrors,
    IReadOnlyCollection<PlannedDeliveryPreviewDto> PlannedDeliveries);

public sealed record PlannedDeliveryPreviewDto(
    string ActionType,
    string TargetType,
    string TargetValue,
    string? RenderedTitle,
    string? RenderedSubject,
    string RenderedBody);

public sealed record PublishEventRequest(
    Guid? ApplicationId,
    string EventType,
    string? Version,
    string? IdempotencyKey,
    string? CorrelationId,
    JsonElement Payload);

public sealed record PublishEventResponseDto(
    Guid EventId,
    Guid OutboxId,
    string EventType,
    string EventVersion,
    bool Deduplicated,
    DateTime PublishedAt);

public sealed record InboxNotificationDto(
    Guid Id,
    string TenantId,
    string UserId,
    Guid PublishedEventId,
    Guid DeliveryJobId,
    string EventType,
    string Category,
    string Severity,
    string Title,
    string Body,
    string? ActionUrl,
    JsonElement Metadata,
    bool IsRead,
    DateTime? ReadAt,
    DateTime? AcknowledgedAt,
    DateTime CreatedAt);

public sealed record InboxPageDto(
    IReadOnlyCollection<InboxNotificationDto> Items,
    int UnreadCount,
    int TotalCount,
    DateTime ServerTimestampUtc);

public sealed record UserPreferenceDto(
    string TenantId,
    string UserId,
    bool InAppEnabled,
    bool EmailEnabled,
    bool ToastEnabled,
    bool QuietHoursEnabled,
    string? QuietHoursStart,
    string? QuietHoursEnd,
    string TimeZoneId,
    IReadOnlyCollection<string> MutedCategories,
    DateTime UpdatedAt);

public sealed record UpdateUserPreferenceRequest(
    bool InAppEnabled,
    bool EmailEnabled,
    bool ToastEnabled,
    bool QuietHoursEnabled,
    string? QuietHoursStart,
    string? QuietHoursEnd,
    string? TimeZoneId,
    IReadOnlyCollection<string>? MutedCategories);

public sealed record DeliveryJobDto(
    Guid Id,
    string TenantId,
    Guid PublishedEventId,
    Guid RuleId,
    Guid? ConnectionId,
    string ActionType,
    string TargetType,
    string TargetValue,
    string? RecipientEmail,
    string Status,
    int AttemptCount,
    int MaxAttempts,
    DateTime NextAttemptAt,
    int? LastStatusCode,
    string? LastError,
    string? ProviderMessageId,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public sealed record AuditLogDto(
    Guid Id,
    string TenantId,
    string ActorId,
    string Action,
    string EntityType,
    string EntityId,
    JsonElement Details,
    DateTime CreatedAt);

public sealed record UsageSummaryDto(
    string TenantId,
    int RegisteredApplications,
    int EventDefinitions,
    int ActiveRules,
    int PublishedEventsLast30Days,
    int DeliveriesSucceeded,
    int DeliveriesFailed,
    int DeliveriesSuppressed,
    int DeliveriesPending,
    IReadOnlyDictionary<string, int> DeliveriesByAction,
    QuotaStatusDto Quota,
    BillingPlaceholderDto Billing);

public sealed record QuotaStatusDto(
    int MonthlyEventLimit,
    int MonthlyEventsUsed,
    bool HardEnforced,
    string Note);

public sealed record BillingPlaceholderDto(
    bool PaidChannelsEnabled,
    decimal CreditBalance,
    decimal MonthlySpendingLimit,
    string Status,
    string Note);

public sealed record RealtimeDispatchMessage(
    string TenantId,
    Guid EventId,
    Guid DeliveryJobId,
    Guid? InboxNotificationId,
    string ActionType,
    string TargetType,
    string TargetValue,
    string EventType,
    string Category,
    string Severity,
    string Title,
    string Body,
    string? ActionUrl,
    string? RefreshKey,
    DateTime CreatedAtUtc);
