using Microsoft.EntityFrameworkCore;
using NexaNotify.Domain.Entities;

namespace NexaNotify.Infrastructure.Persistence;

public sealed class NotifyDbContext : DbContext
{
    public NotifyDbContext(DbContextOptions<NotifyDbContext> options) : base(options) { }

    public DbSet<NotifyApplication> Applications => Set<NotifyApplication>();
    public DbSet<ApiCredential> ApiCredentials => Set<ApiCredential>();
    public DbSet<EventDefinition> EventDefinitions => Set<EventDefinition>();
    public DbSet<NotifyConnection> Connections => Set<NotifyConnection>();
    public DbSet<NotificationTemplate> Templates => Set<NotificationTemplate>();
    public DbSet<NotificationRule> NotificationRules => Set<NotificationRule>();
    public DbSet<PublishedEvent> PublishedEvents => Set<PublishedEvent>();
    public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();
    public DbSet<DeliveryJob> DeliveryJobs => Set<DeliveryJob>();
    public DbSet<InboxNotification> InboxNotifications => Set<InboxNotification>();
    public DbSet<UserPreference> UserPreferences => Set<UserPreference>();
    public DbSet<NotifyAuditLog> AuditLogs => Set<NotifyAuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("nexa_notify");
        const string ts = "timestamp without time zone";

        modelBuilder.Entity<NotifyApplication>(e =>
        {
            e.ToTable("applications");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenantId");
            e.Property(x => x.Code).HasColumnName("code");
            e.Property(x => x.Name).HasColumnName("name");
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.Status).HasColumnName("status");
            e.Property(x => x.CapabilitiesJson).HasColumnName("capabilitiesJson").HasColumnType("jsonb");
            e.Property(x => x.CreatedBy).HasColumnName("createdBy");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt").HasColumnType(ts);
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt").HasColumnType(ts);
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<ApiCredential>(e =>
        {
            e.ToTable("api_credentials");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ApplicationId).HasColumnName("applicationId");
            e.Property(x => x.TenantId).HasColumnName("tenantId");
            e.Property(x => x.Name).HasColumnName("name");
            e.Property(x => x.KeyPrefix).HasColumnName("keyPrefix");
            e.Property(x => x.KeyHash).HasColumnName("keyHash");
            e.Property(x => x.ScopesCsv).HasColumnName("scopesCsv");
            e.Property(x => x.Status).HasColumnName("status");
            e.Property(x => x.ExpiresAt).HasColumnName("expiresAt").HasColumnType(ts);
            e.Property(x => x.LastUsedAt).HasColumnName("lastUsedAt").HasColumnType(ts);
            e.Property(x => x.RevokedAt).HasColumnName("revokedAt").HasColumnType(ts);
            e.Property(x => x.CreatedBy).HasColumnName("createdBy");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt").HasColumnType(ts);
            e.HasIndex(x => x.KeyPrefix);
        });

        modelBuilder.Entity<EventDefinition>(e =>
        {
            e.ToTable("event_definitions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenantId");
            e.Property(x => x.ApplicationId).HasColumnName("applicationId");
            e.Property(x => x.EventType).HasColumnName("eventType");
            e.Property(x => x.Version).HasColumnName("version");
            e.Property(x => x.DisplayName).HasColumnName("displayName");
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.Category).HasColumnName("category");
            e.Property(x => x.PayloadSchemaJson).HasColumnName("payloadSchemaJson").HasColumnType("jsonb");
            e.Property(x => x.SamplePayloadJson).HasColumnName("samplePayloadJson").HasColumnType("jsonb");
            e.Property(x => x.Status).HasColumnName("status");
            e.Property(x => x.CreatedBy).HasColumnName("createdBy");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt").HasColumnType(ts);
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt").HasColumnType(ts);
            e.HasIndex(x => new { x.TenantId, x.ApplicationId, x.EventType, x.Version }).IsUnique();
        });

        modelBuilder.Entity<NotifyConnection>(e =>
        {
            e.ToTable("connections");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenantId");
            e.Property(x => x.ApplicationId).HasColumnName("applicationId");
            e.Property(x => x.Name).HasColumnName("name");
            e.Property(x => x.ChannelType).HasColumnName("channelType");
            e.Property(x => x.EndpointUrl).HasColumnName("endpointUrl");
            e.Property(x => x.ConfigJson).HasColumnName("configJson").HasColumnType("jsonb");
            e.Property(x => x.EncryptedSecret).HasColumnName("encryptedSecret");
            e.Property(x => x.Status).HasColumnName("status");
            e.Property(x => x.IsApproved).HasColumnName("isApproved");
            e.Property(x => x.CreatedBy).HasColumnName("createdBy");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt").HasColumnType(ts);
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt").HasColumnType(ts);
        });

        modelBuilder.Entity<NotificationTemplate>(e =>
        {
            e.ToTable("templates");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenantId");
            e.Property(x => x.Code).HasColumnName("code");
            e.Property(x => x.Name).HasColumnName("name");
            e.Property(x => x.ChannelType).HasColumnName("channelType");
            e.Property(x => x.SubjectTemplate).HasColumnName("subjectTemplate");
            e.Property(x => x.TitleTemplate).HasColumnName("titleTemplate");
            e.Property(x => x.BodyTemplate).HasColumnName("bodyTemplate");
            e.Property(x => x.VariablesJson).HasColumnName("variablesJson").HasColumnType("jsonb");
            e.Property(x => x.Status).HasColumnName("status");
            e.Property(x => x.CreatedBy).HasColumnName("createdBy");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt").HasColumnType(ts);
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt").HasColumnType(ts);
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<NotificationRule>(e =>
        {
            e.ToTable("notification_rules");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenantId");
            e.Property(x => x.ApplicationId).HasColumnName("applicationId");
            e.Property(x => x.EventDefinitionId).HasColumnName("eventDefinitionId");
            e.Property(x => x.Name).HasColumnName("name");
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.Status).HasColumnName("status");
            e.Property(x => x.Priority).HasColumnName("priority");
            e.Property(x => x.ConditionsJson).HasColumnName("conditionsJson").HasColumnType("jsonb");
            e.Property(x => x.TargetsJson).HasColumnName("targetsJson").HasColumnType("jsonb");
            e.Property(x => x.ActionsJson).HasColumnName("actionsJson").HasColumnType("jsonb");
            e.Property(x => x.CreatedBy).HasColumnName("createdBy");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt").HasColumnType(ts);
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt").HasColumnType(ts);
        });

        modelBuilder.Entity<PublishedEvent>(e =>
        {
            e.ToTable("published_events");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenantId");
            e.Property(x => x.ApplicationId).HasColumnName("applicationId");
            e.Property(x => x.EventDefinitionId).HasColumnName("eventDefinitionId");
            e.Property(x => x.EventType).HasColumnName("eventType");
            e.Property(x => x.EventVersion).HasColumnName("eventVersion");
            e.Property(x => x.IdempotencyKey).HasColumnName("idempotencyKey");
            e.Property(x => x.CorrelationId).HasColumnName("correlationId");
            e.Property(x => x.ActorUserId).HasColumnName("actorUserId");
            e.Property(x => x.PayloadJson).HasColumnName("payloadJson").HasColumnType("jsonb");
            e.Property(x => x.Status).HasColumnName("status");
            e.Property(x => x.PublishedAt).HasColumnName("publishedAt").HasColumnType(ts);
            e.Property(x => x.ProcessedAt).HasColumnName("processedAt").HasColumnType(ts);
        });

        modelBuilder.Entity<OutboxEvent>(e =>
        {
            e.ToTable("outbox_events");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenantId");
            e.Property(x => x.PublishedEventId).HasColumnName("publishedEventId");
            e.Property(x => x.Status).HasColumnName("status");
            e.Property(x => x.AttemptCount).HasColumnName("attemptCount");
            e.Property(x => x.MaxAttempts).HasColumnName("maxAttempts");
            e.Property(x => x.NextAttemptAt).HasColumnName("nextAttemptAt").HasColumnType(ts);
            e.Property(x => x.LastError).HasColumnName("lastError");
            e.Property(x => x.LockedUntil).HasColumnName("lockedUntil").HasColumnType(ts);
            e.Property(x => x.CreatedAt).HasColumnName("createdAt").HasColumnType(ts);
            e.Property(x => x.ProcessedAt).HasColumnName("processedAt").HasColumnType(ts);
        });

        modelBuilder.Entity<DeliveryJob>(e =>
        {
            e.ToTable("delivery_jobs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenantId");
            e.Property(x => x.PublishedEventId).HasColumnName("publishedEventId");
            e.Property(x => x.RuleId).HasColumnName("ruleId");
            e.Property(x => x.ConnectionId).HasColumnName("connectionId");
            e.Property(x => x.TemplateId).HasColumnName("templateId");
            e.Property(x => x.IdempotencyKey).HasColumnName("idempotencyKey");
            e.Property(x => x.ActionType).HasColumnName("actionType");
            e.Property(x => x.TargetType).HasColumnName("targetType");
            e.Property(x => x.TargetValue).HasColumnName("targetValue");
            e.Property(x => x.RecipientEmail).HasColumnName("recipientEmail");
            e.Property(x => x.PayloadJson).HasColumnName("payloadJson").HasColumnType("jsonb");
            e.Property(x => x.Status).HasColumnName("status");
            e.Property(x => x.AttemptCount).HasColumnName("attemptCount");
            e.Property(x => x.MaxAttempts).HasColumnName("maxAttempts");
            e.Property(x => x.NextAttemptAt).HasColumnName("nextAttemptAt").HasColumnType(ts);
            e.Property(x => x.LastStatusCode).HasColumnName("lastStatusCode");
            e.Property(x => x.LastError).HasColumnName("lastError");
            e.Property(x => x.ProviderMessageId).HasColumnName("providerMessageId");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt").HasColumnType(ts);
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt").HasColumnType(ts);
            e.Property(x => x.CompletedAt).HasColumnName("completedAt").HasColumnType(ts);
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
        });

        modelBuilder.Entity<InboxNotification>(e =>
        {
            e.ToTable("inbox_notifications");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenantId");
            e.Property(x => x.UserId).HasColumnName("userId");
            e.Property(x => x.PublishedEventId).HasColumnName("publishedEventId");
            e.Property(x => x.DeliveryJobId).HasColumnName("deliveryJobId");
            e.Property(x => x.EventType).HasColumnName("eventType");
            e.Property(x => x.Category).HasColumnName("category");
            e.Property(x => x.Severity).HasColumnName("severity");
            e.Property(x => x.Title).HasColumnName("title");
            e.Property(x => x.Body).HasColumnName("body");
            e.Property(x => x.ActionUrl).HasColumnName("actionUrl");
            e.Property(x => x.MetadataJson).HasColumnName("metadataJson").HasColumnType("jsonb");
            e.Property(x => x.IsRead).HasColumnName("isRead");
            e.Property(x => x.ReadAt).HasColumnName("readAt").HasColumnType(ts);
            e.Property(x => x.AcknowledgedAt).HasColumnName("acknowledgedAt").HasColumnType(ts);
            e.Property(x => x.CreatedAt).HasColumnName("createdAt").HasColumnType(ts);
            e.HasIndex(x => new { x.DeliveryJobId, x.UserId }).IsUnique();
        });

        modelBuilder.Entity<UserPreference>(e =>
        {
            e.ToTable("user_preferences");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenantId");
            e.Property(x => x.UserId).HasColumnName("userId");
            e.Property(x => x.InAppEnabled).HasColumnName("inAppEnabled");
            e.Property(x => x.EmailEnabled).HasColumnName("emailEnabled");
            e.Property(x => x.ToastEnabled).HasColumnName("toastEnabled");
            e.Property(x => x.QuietHoursEnabled).HasColumnName("quietHoursEnabled");
            e.Property(x => x.QuietHoursStart).HasColumnName("quietHoursStart");
            e.Property(x => x.QuietHoursEnd).HasColumnName("quietHoursEnd");
            e.Property(x => x.TimeZoneId).HasColumnName("timeZoneId");
            e.Property(x => x.MutedCategoriesJson).HasColumnName("mutedCategoriesJson").HasColumnType("jsonb");
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt").HasColumnType(ts);
            e.HasIndex(x => new { x.TenantId, x.UserId }).IsUnique();
        });

        modelBuilder.Entity<NotifyAuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenantId");
            e.Property(x => x.ActorId).HasColumnName("actorId");
            e.Property(x => x.Action).HasColumnName("action");
            e.Property(x => x.EntityType).HasColumnName("entityType");
            e.Property(x => x.EntityId).HasColumnName("entityId");
            e.Property(x => x.DetailsJson).HasColumnName("detailsJson").HasColumnType("jsonb");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt").HasColumnType(ts);
        });
    }
}
