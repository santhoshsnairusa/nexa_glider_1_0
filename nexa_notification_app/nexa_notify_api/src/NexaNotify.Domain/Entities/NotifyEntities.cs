namespace NexaNotify.Domain.Entities;

public sealed class NotifyApplication
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = "ACTIVE";
    public string CapabilitiesJson { get; set; } = "{}";
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class ApiCredential
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public string KeyHash { get; set; } = string.Empty;
    public string ScopesCsv { get; set; } = string.Empty;
    public string Status { get; set; } = "ACTIVE";
    public DateTime? ExpiresAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public sealed class EventDefinition
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public Guid ApplicationId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0";
    public string DisplayName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = "GENERAL";
    public string PayloadSchemaJson { get; set; } = "{}";
    public string SamplePayloadJson { get; set; } = "{}";
    public string Status { get; set; } = "ACTIVE";
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class NotifyConnection
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public Guid? ApplicationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ChannelType { get; set; } = string.Empty;
    public string? EndpointUrl { get; set; }
    public string ConfigJson { get; set; } = "{}";
    public string? EncryptedSecret { get; set; }
    public string Status { get; set; } = "ACTIVE";
    public bool IsApproved { get; set; } = true;
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class NotificationTemplate
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ChannelType { get; set; } = string.Empty;
    public string? SubjectTemplate { get; set; }
    public string? TitleTemplate { get; set; }
    public string BodyTemplate { get; set; } = string.Empty;
    public string VariablesJson { get; set; } = "[]";
    public string Status { get; set; } = "ACTIVE";
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class NotificationRule
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public Guid ApplicationId { get; set; }
    public Guid EventDefinitionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = "DRAFT";
    public int Priority { get; set; } = 100;
    public string ConditionsJson { get; set; } = "[]";
    public string TargetsJson { get; set; } = "[]";
    public string ActionsJson { get; set; } = "[]";
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class PublishedEvent
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public Guid ApplicationId { get; set; }
    public Guid EventDefinitionId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string EventVersion { get; set; } = "1.0";
    public string? IdempotencyKey { get; set; }
    public string? CorrelationId { get; set; }
    public string? ActorUserId { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public string Status { get; set; } = "PENDING";
    public DateTime PublishedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
}

public sealed class OutboxEvent
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public Guid PublishedEventId { get; set; }
    public string Status { get; set; } = "PENDING";
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public DateTime NextAttemptAt { get; set; }
    public string? LastError { get; set; }
    public DateTime? LockedUntil { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
}

public sealed class DeliveryJob
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public Guid PublishedEventId { get; set; }
    public Guid RuleId { get; set; }
    public Guid? ConnectionId { get; set; }
    public Guid? TemplateId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public string TargetValue { get; set; } = string.Empty;
    public string? RecipientEmail { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public string Status { get; set; } = "PENDING";
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public DateTime NextAttemptAt { get; set; }
    public int? LastStatusCode { get; set; }
    public string? LastError { get; set; }
    public string? ProviderMessageId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public sealed class InboxNotification
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public Guid PublishedEventId { get; set; }
    public Guid DeliveryJobId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string Category { get; set; } = "GENERAL";
    public string Severity { get; set; } = "INFO";
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? ActionUrl { get; set; }
    public string MetadataJson { get; set; } = "{}";
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class UserPreference
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public bool InAppEnabled { get; set; } = true;
    public bool EmailEnabled { get; set; } = true;
    public bool ToastEnabled { get; set; } = true;
    public bool QuietHoursEnabled { get; set; }
    public string? QuietHoursStart { get; set; }
    public string? QuietHoursEnd { get; set; }
    public string TimeZoneId { get; set; } = "UTC";
    public string MutedCategoriesJson { get; set; } = "[]";
    public DateTime UpdatedAt { get; set; }
}

public sealed class NotifyAuditLog
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public string ActorId { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string DetailsJson { get; set; } = "{}";
    public DateTime CreatedAt { get; set; }
}
