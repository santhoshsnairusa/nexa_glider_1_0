using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NexaNotify.Application.Abstractions;
using NexaNotify.Application.Contracts;
using NexaNotify.Application.Engine;
using NexaNotify.Domain.Constants;
using NexaNotify.Domain.Entities;

namespace NexaNotify.Application.Services;

internal static class NotifyJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public static JsonElement ParseOrEmptyObject(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return JsonDocument.Parse("{}").RootElement.Clone();
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
        catch
        {
            return JsonDocument.Parse("{}").RootElement.Clone();
        }
    }

    public static T DeserializeOrDefault<T>(string? json, T fallback)
    {
        if (string.IsNullOrWhiteSpace(json)) return fallback;
        try { return JsonSerializer.Deserialize<T>(json, Options) ?? fallback; }
        catch { return fallback; }
    }
}

public sealed class ApplicationRegistryService
{
    private readonly INotifyRepository repo;
    private readonly IApiKeyHasher keyHasher;

    public ApplicationRegistryService(INotifyRepository repo, IApiKeyHasher keyHasher)
    {
        this.repo = repo;
        this.keyHasher = keyHasher;
    }

    public async Task<IReadOnlyCollection<NotifyApplicationDto>> ListAsync(string tenantId, CancellationToken ct)
    {
        var items = await repo.ListApplicationsAsync(tenantId, ct);
        return items.Select(ToDto).ToArray();
    }

    public async Task<NotifyResult<NotifyApplicationDto>> CreateAsync(string tenantId, string actorId, CreateApplicationRequest req, CancellationToken ct)
    {
        var code = req.Code?.Trim().ToUpperInvariant() ?? string.Empty;
        var name = req.Name?.Trim() ?? string.Empty;
        if (code.Length < 2 || code.Length > 64)
            return NotifyResult<NotifyApplicationDto>.Fail("INVALID_CODE", "Application code must be 2-64 characters.");
        if (string.IsNullOrWhiteSpace(name))
            return NotifyResult<NotifyApplicationDto>.Fail("INVALID_NAME", "Application name is required.");

        var existing = await repo.GetApplicationByCodeAsync(tenantId, code, ct);
        if (existing is not null)
            return NotifyResult<NotifyApplicationDto>.Fail("DUPLICATE_APPLICATION", $"Application code '{code}' already exists in this tenant.");

        var now = DateTime.UtcNow;
        var caps = req.Capabilities ?? new ApplicationCapabilitiesDto([], [], [], [NotifyConstants.ActionTypes.Inbox, NotifyConstants.ActionTypes.Toast]);
        var entity = new NotifyApplication
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = code,
            Name = name,
            Description = req.Description?.Trim(),
            Status = "ACTIVE",
            CapabilitiesJson = JsonSerializer.Serialize(caps, NotifyJson.Options),
            CreatedBy = actorId,
            CreatedAt = now,
            UpdatedAt = now
        };

        await repo.AddApplicationAsync(entity, ct);
        await repo.AddAuditLogAsync(Audit(tenantId, actorId, "APPLICATION_CREATED", "APPLICATION", entity.Id.ToString(), new { entity.Code, entity.Name }), ct);
        return NotifyResult<NotifyApplicationDto>.Ok(ToDto(entity));
    }

    public async Task<NotifyResult<NotifyApplicationDto>> UpdateAsync(string tenantId, string actorId, Guid id, UpdateApplicationRequest req, CancellationToken ct)
    {
        var entity = await repo.GetApplicationAsync(tenantId, id, ct);
        if (entity is null)
            return NotifyResult<NotifyApplicationDto>.Fail("APPLICATION_NOT_FOUND", "Application not found.");

        if (!string.IsNullOrWhiteSpace(req.Name)) entity.Name = req.Name.Trim();
        if (req.Description is not null) entity.Description = req.Description.Trim();
        if (!string.IsNullOrWhiteSpace(req.Status))
        {
            var status = req.Status.Trim().ToUpperInvariant();
            if (status is not ("ACTIVE" or "PAUSED" or "DISABLED"))
                return NotifyResult<NotifyApplicationDto>.Fail("INVALID_STATUS", "Status must be ACTIVE, PAUSED, or DISABLED.");
            entity.Status = status;
        }
        if (req.Capabilities is not null)
            entity.CapabilitiesJson = JsonSerializer.Serialize(req.Capabilities, NotifyJson.Options);

        entity.UpdatedAt = DateTime.UtcNow;
        await repo.UpdateApplicationAsync(entity, ct);
        await repo.AddAuditLogAsync(Audit(tenantId, actorId, "APPLICATION_UPDATED", "APPLICATION", entity.Id.ToString(), new { entity.Status }), ct);
        return NotifyResult<NotifyApplicationDto>.Ok(ToDto(entity));
    }

    public async Task<IReadOnlyCollection<ApiCredentialDto>> ListCredentialsAsync(string tenantId, Guid applicationId, CancellationToken ct)
    {
        var creds = await repo.ListCredentialsAsync(tenantId, applicationId, ct);
        return creds.Select(ToCredentialDto).ToArray();
    }

    public async Task<NotifyResult<IssuedApiCredentialDto>> IssueCredentialAsync(string tenantId, string actorId, Guid applicationId, CreateCredentialRequest req, CancellationToken ct)
    {
        var app = await repo.GetApplicationAsync(tenantId, applicationId, ct);
        if (app is null)
            return NotifyResult<IssuedApiCredentialDto>.Fail("APPLICATION_NOT_FOUND", "Application not found.");

        if (string.IsNullOrWhiteSpace(req.Name))
            return NotifyResult<IssuedApiCredentialDto>.Fail("INVALID_CREDENTIAL_NAME", "Credential name is required.");

        var scopes = (req.Scopes ?? Array.Empty<string>())
            .Select(s => s.Trim().ToLowerInvariant())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct()
            .ToArray();

        if (scopes.Length == 0 || scopes.Any(s => !NotifyConstants.CredentialScopes.All.Contains(s)))
            return NotifyResult<IssuedApiCredentialDto>.Fail("INVALID_SCOPES", "Provide one or more valid credential scopes (events:publish, events:read, rules:read, webhooks:manage).");

        var (plainKey, prefix, hash) = keyHasher.GenerateKey();
        var entity = new ApiCredential
        {
            Id = Guid.NewGuid(),
            ApplicationId = app.Id,
            TenantId = tenantId,
            Name = req.Name.Trim(),
            KeyPrefix = prefix,
            KeyHash = hash,
            ScopesCsv = string.Join(",", scopes),
            Status = "ACTIVE",
            ExpiresAt = req.ExpiresAt?.ToUniversalTime(),
            CreatedBy = actorId,
            CreatedAt = DateTime.UtcNow
        };

        await repo.AddCredentialAsync(entity, ct);
        await repo.AddAuditLogAsync(Audit(tenantId, actorId, "CREDENTIAL_ISSUED", "API_CREDENTIAL", entity.Id.ToString(), new { app.Code, entity.KeyPrefix, scopes }), ct);
        return NotifyResult<IssuedApiCredentialDto>.Ok(new IssuedApiCredentialDto(ToCredentialDto(entity), plainKey));
    }

    public async Task<NotifyResult<bool>> RevokeCredentialAsync(string tenantId, string actorId, Guid applicationId, Guid credentialId, CancellationToken ct)
    {
        var cred = await repo.GetCredentialAsync(tenantId, applicationId, credentialId, ct);
        if (cred is null)
            return NotifyResult<bool>.Fail("CREDENTIAL_NOT_FOUND", "Credential not found.");

        cred.Status = "REVOKED";
        cred.RevokedAt = DateTime.UtcNow;
        await repo.UpdateCredentialAsync(cred, ct);
        await repo.AddAuditLogAsync(Audit(tenantId, actorId, "CREDENTIAL_REVOKED", "API_CREDENTIAL", cred.Id.ToString(), new { cred.KeyPrefix }), ct);
        return NotifyResult<bool>.Ok(true);
    }

    public async Task<ValidatedApiKeyContext?> ValidateApiKeyAsync(string plainTextKey, CancellationToken ct)
    {
        var prefix = keyHasher.ExtractPrefix(plainTextKey);
        if (string.IsNullOrWhiteSpace(prefix)) return null;

        var cred = await repo.FindActiveCredentialByPrefixAsync(prefix, ct);
        if (cred is null || cred.Status != "ACTIVE" || cred.RevokedAt.HasValue) return null;
        if (cred.ExpiresAt.HasValue && cred.ExpiresAt.Value <= DateTime.UtcNow) return null;

        var computed = keyHasher.ComputeHash(plainTextKey);
        var a = Encoding.UTF8.GetBytes(computed);
        var b = Encoding.UTF8.GetBytes(cred.KeyHash);
        if (a.Length != b.Length || !CryptographicOperations.FixedTimeEquals(a, b))
            return null;

        cred.LastUsedAt = DateTime.UtcNow;
        await repo.UpdateCredentialAsync(cred, ct);

        var scopes = cred.ScopesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new ValidatedApiKeyContext(cred.Id, cred.ApplicationId, cred.TenantId, scopes);
    }

    internal static NotifyAuditLog Audit(string tenantId, string actorId, string action, string entityType, string entityId, object details) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = tenantId,
        ActorId = actorId,
        Action = action,
        EntityType = entityType,
        EntityId = entityId,
        DetailsJson = JsonSerializer.Serialize(details, NotifyJson.Options),
        CreatedAt = DateTime.UtcNow
    };

    private static NotifyApplicationDto ToDto(NotifyApplication a) => new(
        a.Id,
        a.TenantId,
        a.Code,
        a.Name,
        a.Description,
        a.Status,
        NotifyJson.DeserializeOrDefault(a.CapabilitiesJson, new ApplicationCapabilitiesDto([], [], [], [])),
        a.CreatedBy,
        a.CreatedAt,
        a.UpdatedAt);

    private static ApiCredentialDto ToCredentialDto(ApiCredential c) => new(
        c.Id,
        c.ApplicationId,
        c.TenantId,
        c.Name,
        c.KeyPrefix,
        c.ScopesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
        c.Status,
        c.ExpiresAt,
        c.LastUsedAt,
        c.RevokedAt,
        c.CreatedAt);
}

public sealed class EventCatalogService
{
    private readonly INotifyRepository repo;

    public EventCatalogService(INotifyRepository repo) => this.repo = repo;

    public async Task<IReadOnlyCollection<EventDefinitionDto>> ListAsync(string tenantId, Guid? applicationId, CancellationToken ct)
    {
        var items = await repo.ListEventDefinitionsAsync(tenantId, applicationId, ct);
        return items.Select(ToDto).ToArray();
    }

    public async Task<NotifyResult<EventDefinitionDto>> CreateAsync(string tenantId, string actorId, CreateEventDefinitionRequest req, CancellationToken ct)
    {
        var app = await repo.GetApplicationAsync(tenantId, req.ApplicationId, ct);
        if (app is null)
            return NotifyResult<EventDefinitionDto>.Fail("APPLICATION_NOT_FOUND", "Registered application not found in this tenant.");

        var eventType = req.EventType?.Trim() ?? string.Empty;
        var version = string.IsNullOrWhiteSpace(req.Version) ? "1.0" : req.Version.Trim();
        if (eventType.Length < 3 || eventType.Length > 120)
            return NotifyResult<EventDefinitionDto>.Fail("INVALID_EVENT_TYPE", "EventType must be 3-120 characters (e.g. 'invoice.overdue').");

        var existing = await repo.FindEventDefinitionAsync(tenantId, app.Id, eventType, version, ct);
        if (existing is not null)
            return NotifyResult<EventDefinitionDto>.Fail("DUPLICATE_EVENT_VERSION", $"Event '{eventType}' v{version} already exists.");

        if (req.PayloadSchema.ValueKind != JsonValueKind.Object)
            return NotifyResult<EventDefinitionDto>.Fail("INVALID_SCHEMA", "PayloadSchema must be a valid JSON Schema object.");

        var sample = req.SamplePayload is { ValueKind: JsonValueKind.Object } s ? s : NotifyJson.ParseOrEmptyObject("{}");
        var now = DateTime.UtcNow;
        var entity = new EventDefinition
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ApplicationId = app.Id,
            EventType = eventType,
            Version = version,
            DisplayName = string.IsNullOrWhiteSpace(req.DisplayName) ? eventType : req.DisplayName.Trim(),
            Description = req.Description?.Trim(),
            Category = string.IsNullOrWhiteSpace(req.Category) ? "GENERAL" : req.Category.Trim().ToUpperInvariant(),
            PayloadSchemaJson = req.PayloadSchema.GetRawText(),
            SamplePayloadJson = sample.GetRawText(),
            Status = "ACTIVE",
            CreatedBy = actorId,
            CreatedAt = now,
            UpdatedAt = now
        };

        await repo.AddEventDefinitionAsync(entity, ct);
        await repo.AddAuditLogAsync(ApplicationRegistryService.Audit(tenantId, actorId, "EVENT_DEFINED", "EVENT_DEFINITION", entity.Id.ToString(), new { entity.EventType, entity.Version }), ct);
        return NotifyResult<EventDefinitionDto>.Ok(ToDto(entity));
    }

    public async Task<NotifyResult<EventDefinitionDto>> UpdateAsync(string tenantId, string actorId, Guid id, UpdateEventDefinitionRequest req, CancellationToken ct)
    {
        var entity = await repo.GetEventDefinitionAsync(tenantId, id, ct);
        if (entity is null)
            return NotifyResult<EventDefinitionDto>.Fail("EVENT_DEFINITION_NOT_FOUND", "Event definition not found.");

        if (!string.IsNullOrWhiteSpace(req.DisplayName)) entity.DisplayName = req.DisplayName.Trim();
        if (req.Description is not null) entity.Description = req.Description.Trim();
        if (!string.IsNullOrWhiteSpace(req.Category)) entity.Category = req.Category.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(req.Status)) entity.Status = req.Status.Trim().ToUpperInvariant();
        if (req.PayloadSchema is { ValueKind: JsonValueKind.Object } schema) entity.PayloadSchemaJson = schema.GetRawText();
        if (req.SamplePayload is { ValueKind: JsonValueKind.Object } sample) entity.SamplePayloadJson = sample.GetRawText();

        entity.UpdatedAt = DateTime.UtcNow;
        await repo.UpdateEventDefinitionAsync(entity, ct);
        return NotifyResult<EventDefinitionDto>.Ok(ToDto(entity));
    }

    internal static EventDefinitionDto ToDto(EventDefinition e) => new(
        e.Id,
        e.TenantId,
        e.ApplicationId,
        e.EventType,
        e.Version,
        e.DisplayName,
        e.Description,
        e.Category,
        NotifyJson.ParseOrEmptyObject(e.PayloadSchemaJson),
        NotifyJson.ParseOrEmptyObject(e.SamplePayloadJson),
        e.Status,
        e.CreatedAt,
        e.UpdatedAt);
}

public sealed class ConnectionService
{
    private readonly INotifyRepository repo;
    private readonly ISecretProtector secretProtector;
    private readonly IWebhookDestinationValidator destinationValidator;

    public ConnectionService(INotifyRepository repo, ISecretProtector secretProtector, IWebhookDestinationValidator destinationValidator)
    {
        this.repo = repo;
        this.secretProtector = secretProtector;
        this.destinationValidator = destinationValidator;
    }

    public async Task<IReadOnlyCollection<ConnectionDto>> ListAsync(string tenantId, CancellationToken ct)
    {
        var items = await repo.ListConnectionsAsync(tenantId, ct);
        return items.Select(ToDto).ToArray();
    }

    public async Task<NotifyResult<ConnectionDto>> CreateAsync(string tenantId, string actorId, CreateConnectionRequest req, CancellationToken ct)
    {
        var channel = req.ChannelType?.Trim().ToUpperInvariant() ?? string.Empty;
        if (NotifyConstants.ChannelTypes.ComingSoon.Contains(channel))
            return NotifyResult<ConnectionDto>.Fail("CHANNEL_COMING_SOON", $"Channel '{channel}' is marked Coming Soon and cannot be provisioned yet.");
        if (!NotifyConstants.ChannelTypes.SupportedConnections.Contains(channel))
            return NotifyResult<ConnectionDto>.Fail("UNSUPPORTED_CHANNEL", $"Supported connection channels are: {string.Join(", ", NotifyConstants.ChannelTypes.SupportedConnections)}.");
        if (string.IsNullOrWhiteSpace(req.Name))
            return NotifyResult<ConnectionDto>.Fail("INVALID_NAME", "Connection name is required.");

        string? normalizedEndpoint = null;
        if (channel == NotifyConstants.ChannelTypes.Webhook)
        {
            var validation = await destinationValidator.ValidateAsync(req.EndpointUrl ?? string.Empty, ct);
            if (!validation.Succeeded)
                return NotifyResult<ConnectionDto>.Fail(validation.ErrorCode!, validation.ErrorMessage!);
            normalizedEndpoint = validation.Data!.ToString();
            if (string.IsNullOrWhiteSpace(req.Secret) || req.Secret.Trim().Length < 16)
                return NotifyResult<ConnectionDto>.Fail("INVALID_WEBHOOK_SECRET", "Webhook signing secret must be at least 16 characters.");
        }

        var now = DateTime.UtcNow;
        var entity = new NotifyConnection
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ApplicationId = req.ApplicationId,
            Name = req.Name.Trim(),
            ChannelType = channel,
            EndpointUrl = normalizedEndpoint,
            ConfigJson = req.Config is { ValueKind: JsonValueKind.Object } cfg ? cfg.GetRawText() : "{}",
            EncryptedSecret = string.IsNullOrWhiteSpace(req.Secret) ? null : secretProtector.Protect(req.Secret.Trim()),
            Status = "ACTIVE",
            IsApproved = req.IsApproved ?? true,
            CreatedBy = actorId,
            CreatedAt = now,
            UpdatedAt = now
        };

        await repo.AddConnectionAsync(entity, ct);
        await repo.AddAuditLogAsync(ApplicationRegistryService.Audit(tenantId, actorId, "CONNECTION_CREATED", "CONNECTION", entity.Id.ToString(), new { entity.Name, entity.ChannelType, entity.EndpointUrl }), ct);
        return NotifyResult<ConnectionDto>.Ok(ToDto(entity));
    }

    public async Task<NotifyResult<ConnectionDto>> UpdateAsync(string tenantId, string actorId, Guid id, UpdateConnectionRequest req, CancellationToken ct)
    {
        var entity = await repo.GetConnectionAsync(tenantId, id, ct);
        if (entity is null)
            return NotifyResult<ConnectionDto>.Fail("CONNECTION_NOT_FOUND", "Connection not found.");

        if (!string.IsNullOrWhiteSpace(req.Name)) entity.Name = req.Name.Trim();
        if (!string.IsNullOrWhiteSpace(req.EndpointUrl) && entity.ChannelType == NotifyConstants.ChannelTypes.Webhook)
        {
            var validation = await destinationValidator.ValidateAsync(req.EndpointUrl, ct);
            if (!validation.Succeeded)
                return NotifyResult<ConnectionDto>.Fail(validation.ErrorCode!, validation.ErrorMessage!);
            entity.EndpointUrl = validation.Data!.ToString();
        }
        if (req.Config is { ValueKind: JsonValueKind.Object } cfg) entity.ConfigJson = cfg.GetRawText();
        if (!string.IsNullOrWhiteSpace(req.Secret)) entity.EncryptedSecret = secretProtector.Protect(req.Secret.Trim());
        if (!string.IsNullOrWhiteSpace(req.Status)) entity.Status = req.Status.Trim().ToUpperInvariant();
        if (req.IsApproved.HasValue) entity.IsApproved = req.IsApproved.Value;

        entity.UpdatedAt = DateTime.UtcNow;
        await repo.UpdateConnectionAsync(entity, ct);
        await repo.AddAuditLogAsync(ApplicationRegistryService.Audit(tenantId, actorId, "CONNECTION_UPDATED", "CONNECTION", entity.Id.ToString(), new { entity.Status, entity.IsApproved }), ct);
        return NotifyResult<ConnectionDto>.Ok(ToDto(entity));
    }

    private static ConnectionDto ToDto(NotifyConnection c) => new(
        c.Id,
        c.TenantId,
        c.ApplicationId,
        c.Name,
        c.ChannelType,
        c.EndpointUrl,
        NotifyJson.ParseOrEmptyObject(c.ConfigJson),
        !string.IsNullOrWhiteSpace(c.EncryptedSecret),
        c.Status,
        c.IsApproved,
        c.CreatedAt,
        c.UpdatedAt);
}

public sealed class TemplateService
{
    private readonly INotifyRepository repo;

    public TemplateService(INotifyRepository repo) => this.repo = repo;

    public async Task<IReadOnlyCollection<TemplateDto>> ListAsync(string tenantId, CancellationToken ct)
    {
        var items = await repo.ListTemplatesAsync(tenantId, ct);
        return items.Select(ToDto).ToArray();
    }

    public async Task<NotifyResult<TemplateDto>> CreateAsync(string tenantId, string actorId, CreateTemplateRequest req, CancellationToken ct)
    {
        var code = req.Code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (code.Length < 2 || code.Length > 80)
            return NotifyResult<TemplateDto>.Fail("INVALID_CODE", "Template code must be 2-80 characters.");
        if (string.IsNullOrWhiteSpace(req.BodyTemplate))
            return NotifyResult<TemplateDto>.Fail("INVALID_BODY", "Body template is required.");

        var existing = await repo.GetTemplateByCodeAsync(tenantId, code, ct);
        if (existing is not null)
            return NotifyResult<TemplateDto>.Fail("DUPLICATE_TEMPLATE", $"Template code '{code}' already exists.");

        var now = DateTime.UtcNow;
        var entity = new NotificationTemplate
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = code,
            Name = string.IsNullOrWhiteSpace(req.Name) ? code : req.Name.Trim(),
            ChannelType = string.IsNullOrWhiteSpace(req.ChannelType) ? NotifyConstants.ChannelTypes.InApp : req.ChannelType.Trim().ToUpperInvariant(),
            SubjectTemplate = req.SubjectTemplate,
            TitleTemplate = req.TitleTemplate,
            BodyTemplate = req.BodyTemplate,
            VariablesJson = JsonSerializer.Serialize(req.Variables ?? Array.Empty<string>(), NotifyJson.Options),
            Status = "ACTIVE",
            CreatedBy = actorId,
            CreatedAt = now,
            UpdatedAt = now
        };

        await repo.AddTemplateAsync(entity, ct);
        await repo.AddAuditLogAsync(ApplicationRegistryService.Audit(tenantId, actorId, "TEMPLATE_CREATED", "TEMPLATE", entity.Id.ToString(), new { entity.Code }), ct);
        return NotifyResult<TemplateDto>.Ok(ToDto(entity));
    }

    public async Task<NotifyResult<TemplateDto>> UpdateAsync(string tenantId, string actorId, Guid id, UpdateTemplateRequest req, CancellationToken ct)
    {
        var entity = await repo.GetTemplateAsync(tenantId, id, ct);
        if (entity is null)
            return NotifyResult<TemplateDto>.Fail("TEMPLATE_NOT_FOUND", "Template not found.");

        if (!string.IsNullOrWhiteSpace(req.Name)) entity.Name = req.Name.Trim();
        if (req.SubjectTemplate is not null) entity.SubjectTemplate = req.SubjectTemplate;
        if (req.TitleTemplate is not null) entity.TitleTemplate = req.TitleTemplate;
        if (!string.IsNullOrWhiteSpace(req.BodyTemplate)) entity.BodyTemplate = req.BodyTemplate;
        if (req.Variables is not null) entity.VariablesJson = JsonSerializer.Serialize(req.Variables, NotifyJson.Options);
        if (!string.IsNullOrWhiteSpace(req.Status)) entity.Status = req.Status.Trim().ToUpperInvariant();

        entity.UpdatedAt = DateTime.UtcNow;
        await repo.UpdateTemplateAsync(entity, ct);
        return NotifyResult<TemplateDto>.Ok(ToDto(entity));
    }

    public RenderedTemplateDto Preview(PreviewTemplateRequest req)
    {
        var isHtml = string.Equals(req.ChannelType, NotifyConstants.ChannelTypes.SmtpEmail, StringComparison.OrdinalIgnoreCase);
        return new RenderedTemplateDto(
            string.IsNullOrWhiteSpace(req.SubjectTemplate) ? null : TemplateRenderer.Render(req.SubjectTemplate, req.SamplePayload),
            string.IsNullOrWhiteSpace(req.TitleTemplate) ? null : TemplateRenderer.Render(req.TitleTemplate, req.SamplePayload),
            TemplateRenderer.Render(req.BodyTemplate, req.SamplePayload, htmlEncode: isHtml));
    }

    private static TemplateDto ToDto(NotificationTemplate t) => new(
        t.Id,
        t.TenantId,
        t.Code,
        t.Name,
        t.ChannelType,
        t.SubjectTemplate,
        t.TitleTemplate,
        t.BodyTemplate,
        NotifyJson.DeserializeOrDefault<string[]>(t.VariablesJson, []),
        t.Status,
        t.CreatedAt,
        t.UpdatedAt);
}

public sealed class RuleService
{
    private readonly INotifyRepository repo;

    public RuleService(INotifyRepository repo) => this.repo = repo;

    public async Task<IReadOnlyCollection<NotificationRuleDto>> ListAsync(string tenantId, Guid? eventDefinitionId, string? status, CancellationToken ct)
    {
        var items = await repo.ListRulesAsync(tenantId, eventDefinitionId, status, ct);
        return items.Select(ToDto).ToArray();
    }

    public async Task<NotifyResult<NotificationRuleDto>> CreateAsync(string tenantId, string actorId, CreateRuleRequest req, CancellationToken ct)
    {
        var evt = await repo.GetEventDefinitionAsync(tenantId, req.EventDefinitionId, ct);
        if (evt is null || evt.ApplicationId != req.ApplicationId)
            return NotifyResult<NotificationRuleDto>.Fail("EVENT_DEFINITION_NOT_FOUND", "Event definition not found for this application.");

        var validation = ValidateRuleParts(req.Name, req.Status ?? NotifyConstants.RuleStatuses.Draft, req.Conditions ?? [], req.Targets, req.Actions);
        if (validation is not null)
            return NotifyResult<NotificationRuleDto>.Fail("INVALID_RULE", validation);

        var now = DateTime.UtcNow;
        var entity = new NotificationRule
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ApplicationId = req.ApplicationId,
            EventDefinitionId = req.EventDefinitionId,
            Name = req.Name.Trim(),
            Description = req.Description?.Trim(),
            Status = (req.Status ?? NotifyConstants.RuleStatuses.Draft).Trim().ToUpperInvariant(),
            Priority = req.Priority ?? 100,
            ConditionsJson = JsonSerializer.Serialize(req.Conditions ?? [], NotifyJson.Options),
            TargetsJson = JsonSerializer.Serialize(req.Targets, NotifyJson.Options),
            ActionsJson = JsonSerializer.Serialize(req.Actions, NotifyJson.Options),
            CreatedBy = actorId,
            CreatedAt = now,
            UpdatedAt = now
        };

        await repo.AddRuleAsync(entity, ct);
        await repo.AddAuditLogAsync(ApplicationRegistryService.Audit(tenantId, actorId, "RULE_CREATED", "RULE", entity.Id.ToString(), new { entity.Name, entity.Status }), ct);
        return NotifyResult<NotificationRuleDto>.Ok(ToDto(entity));
    }

    public async Task<NotifyResult<NotificationRuleDto>> UpdateAsync(string tenantId, string actorId, Guid id, UpdateRuleRequest req, CancellationToken ct)
    {
        var entity = await repo.GetRuleAsync(tenantId, id, ct);
        if (entity is null)
            return NotifyResult<NotificationRuleDto>.Fail("RULE_NOT_FOUND", "Rule not found.");

        var nextName = string.IsNullOrWhiteSpace(req.Name) ? entity.Name : req.Name.Trim();
        var nextStatus = string.IsNullOrWhiteSpace(req.Status) ? entity.Status : req.Status.Trim().ToUpperInvariant();
        var nextConditions = req.Conditions ?? NotifyJson.DeserializeOrDefault<RuleConditionSpec[]>(entity.ConditionsJson, []);
        var nextTargets = req.Targets ?? NotifyJson.DeserializeOrDefault<RuleTargetSpec[]>(entity.TargetsJson, []);
        var nextActions = req.Actions ?? NotifyJson.DeserializeOrDefault<RuleActionSpec[]>(entity.ActionsJson, []);

        var validation = ValidateRuleParts(nextName, nextStatus, nextConditions, nextTargets, nextActions);
        if (validation is not null)
            return NotifyResult<NotificationRuleDto>.Fail("INVALID_RULE", validation);

        entity.Name = nextName;
        if (req.Description is not null) entity.Description = req.Description.Trim();
        entity.Status = nextStatus;
        if (req.Priority.HasValue) entity.Priority = req.Priority.Value;
        entity.ConditionsJson = JsonSerializer.Serialize(nextConditions, NotifyJson.Options);
        entity.TargetsJson = JsonSerializer.Serialize(nextTargets, NotifyJson.Options);
        entity.ActionsJson = JsonSerializer.Serialize(nextActions, NotifyJson.Options);
        entity.UpdatedAt = DateTime.UtcNow;

        await repo.UpdateRuleAsync(entity, ct);
        await repo.AddAuditLogAsync(ApplicationRegistryService.Audit(tenantId, actorId, "RULE_UPDATED", "RULE", entity.Id.ToString(), new { entity.Status }), ct);
        return NotifyResult<NotificationRuleDto>.Ok(ToDto(entity));
    }

    public async Task<NotifyResult<RuleTestPreviewDto>> TestRuleAsync(string tenantId, Guid ruleId, TestRuleRequest req, CancellationToken ct)
    {
        var rule = await repo.GetRuleAsync(tenantId, ruleId, ct);
        if (rule is null)
            return NotifyResult<RuleTestPreviewDto>.Fail("RULE_NOT_FOUND", "Rule not found.");

        var evt = await repo.GetEventDefinitionAsync(tenantId, rule.EventDefinitionId, ct);
        if (evt is null)
            return NotifyResult<RuleTestPreviewDto>.Fail("EVENT_DEFINITION_NOT_FOUND", "Event definition not found.");

        var schema = NotifyJson.ParseOrEmptyObject(evt.PayloadSchemaJson);
        var schemaErrors = PayloadSchemaValidator.Validate(schema, req.SamplePayload);
        var conditions = NotifyJson.DeserializeOrDefault<RuleConditionSpec[]>(rule.ConditionsJson, []);
        var matched = schemaErrors.Count == 0 && RuleConditionEvaluator.EvaluateAll(conditions, req.SamplePayload);

        var planned = new List<PlannedDeliveryPreviewDto>();
        if (matched)
        {
            var targets = NotifyJson.DeserializeOrDefault<RuleTargetSpec[]>(rule.TargetsJson, []);
            var actions = NotifyJson.DeserializeOrDefault<RuleActionSpec[]>(rule.ActionsJson, []);

            foreach (var action in actions)
            {
                NotificationTemplate? tpl = null;
                if (action.TemplateId.HasValue)
                    tpl = await repo.GetTemplateAsync(tenantId, action.TemplateId.Value, ct);

                var titleTpl = action.TitleTemplate ?? tpl?.TitleTemplate ?? evt.DisplayName;
                var subjectTpl = action.SubjectTemplate ?? tpl?.SubjectTemplate ?? titleTpl;
                var bodyTpl = action.BodyTemplate ?? tpl?.BodyTemplate ?? $"Event {evt.EventType} triggered.";

                foreach (var target in targets)
                {
                    planned.Add(new PlannedDeliveryPreviewDto(
                        action.ActionType.ToUpperInvariant(),
                        target.TargetType.ToUpperInvariant(),
                        TemplateRenderer.Render(target.Value, req.SamplePayload),
                        TemplateRenderer.Render(titleTpl, req.SamplePayload),
                        TemplateRenderer.Render(subjectTpl, req.SamplePayload),
                        TemplateRenderer.Render(bodyTpl, req.SamplePayload)));
                }
            }
        }

        return NotifyResult<RuleTestPreviewDto>.Ok(new RuleTestPreviewDto(matched, schemaErrors, planned));
    }

    private static string? ValidateRuleParts(
        string name,
        string status,
        IReadOnlyCollection<RuleConditionSpec> conditions,
        IReadOnlyCollection<RuleTargetSpec> targets,
        IReadOnlyCollection<RuleActionSpec> actions)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Rule name is required.";
        if (!NotifyConstants.RuleStatuses.All.Contains(status)) return "Rule status must be DRAFT, ACTIVE, or PAUSED.";
        if (targets.Count == 0) return "At least one rule target is required.";
        if (actions.Count == 0) return "At least one rule action is required.";

        foreach (var c in conditions)
        {
            if (string.IsNullOrWhiteSpace(c.Field)) return "Condition field path is required.";
            if (!NotifyConstants.ConditionOperators.All.Contains(c.Operator)) return $"Unsupported condition operator '{c.Operator}'.";
        }
        foreach (var t in targets)
        {
            if (!NotifyConstants.TargetTypes.All.Contains(t.TargetType)) return $"Unsupported target type '{t.TargetType}'.";
            if (string.IsNullOrWhiteSpace(t.Value)) return "Target value is required.";
        }
        foreach (var a in actions)
        {
            if (!NotifyConstants.ActionTypes.All.Contains(a.ActionType)) return $"Unsupported action type '{a.ActionType}'.";
        }

        return null;
    }

    internal static NotificationRuleDto ToDto(NotificationRule r) => new(
        r.Id,
        r.TenantId,
        r.ApplicationId,
        r.EventDefinitionId,
        r.Name,
        r.Description,
        r.Status,
        r.Priority,
        NotifyJson.DeserializeOrDefault<RuleConditionSpec[]>(r.ConditionsJson, []),
        NotifyJson.DeserializeOrDefault<RuleTargetSpec[]>(r.TargetsJson, []),
        NotifyJson.DeserializeOrDefault<RuleActionSpec[]>(r.ActionsJson, []),
        r.CreatedAt,
        r.UpdatedAt);
}

public sealed class InboxPreferenceService
{
    private readonly INotifyRepository repo;

    public InboxPreferenceService(INotifyRepository repo) => this.repo = repo;

    public async Task<InboxPageDto> ListInboxAsync(string tenantId, string userId, bool unreadOnly, DateTime? sinceUtc, int limit, CancellationToken ct)
    {
        var clamped = Math.Clamp(limit, 1, 100);
        var (items, unread, total) = await repo.ListInboxAsync(tenantId, userId, unreadOnly, sinceUtc, clamped, ct);
        return new InboxPageDto(items.Select(ToInboxDto).ToArray(), unread, total, DateTime.UtcNow);
    }

    public async Task<InboxNotificationDto?> MarkReadAsync(string tenantId, string userId, Guid id, CancellationToken ct)
    {
        var item = await repo.MarkInboxReadAsync(tenantId, userId, id, DateTime.UtcNow, ct);
        return item is null ? null : ToInboxDto(item);
    }

    public async Task<InboxNotificationDto?> AcknowledgeAsync(string tenantId, string userId, Guid id, CancellationToken ct)
    {
        var item = await repo.MarkInboxAcknowledgedAsync(tenantId, userId, id, DateTime.UtcNow, ct);
        return item is null ? null : ToInboxDto(item);
    }

    public Task<int> MarkAllReadAsync(string tenantId, string userId, CancellationToken ct)
        => repo.MarkAllInboxReadAsync(tenantId, userId, DateTime.UtcNow, ct);

    public async Task<UserPreferenceDto> GetPreferenceAsync(string tenantId, string userId, CancellationToken ct)
    {
        var pref = await repo.GetUserPreferenceAsync(tenantId, userId, ct);
        if (pref is null)
        {
            return new UserPreferenceDto(tenantId, userId, true, true, true, false, "22:00", "07:00", "UTC", [], DateTime.UtcNow);
        }
        return ToPreferenceDto(pref);
    }

    public async Task<UserPreferenceDto> UpdatePreferenceAsync(string tenantId, string userId, UpdateUserPreferenceRequest req, CancellationToken ct)
    {
        var entity = new UserPreference
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            UserId = userId,
            InAppEnabled = req.InAppEnabled,
            EmailEnabled = req.EmailEnabled,
            ToastEnabled = req.ToastEnabled,
            QuietHoursEnabled = req.QuietHoursEnabled,
            QuietHoursStart = req.QuietHoursStart?.Trim(),
            QuietHoursEnd = req.QuietHoursEnd?.Trim(),
            TimeZoneId = string.IsNullOrWhiteSpace(req.TimeZoneId) ? "UTC" : req.TimeZoneId.Trim(),
            MutedCategoriesJson = JsonSerializer.Serialize(req.MutedCategories ?? [], NotifyJson.Options),
            UpdatedAt = DateTime.UtcNow
        };
        var saved = await repo.UpsertUserPreferenceAsync(entity, ct);
        return ToPreferenceDto(saved);
    }

    internal static InboxNotificationDto ToInboxDto(InboxNotification n) => new(
        n.Id,
        n.TenantId,
        n.UserId,
        n.PublishedEventId,
        n.DeliveryJobId,
        n.EventType,
        n.Category,
        n.Severity,
        n.Title,
        n.Body,
        n.ActionUrl,
        NotifyJson.ParseOrEmptyObject(n.MetadataJson),
        n.IsRead,
        n.ReadAt,
        n.AcknowledgedAt,
        n.CreatedAt);

    private static UserPreferenceDto ToPreferenceDto(UserPreference p) => new(
        p.TenantId,
        p.UserId,
        p.InAppEnabled,
        p.EmailEnabled,
        p.ToastEnabled,
        p.QuietHoursEnabled,
        p.QuietHoursStart,
        p.QuietHoursEnd,
        p.TimeZoneId,
        NotifyJson.DeserializeOrDefault<string[]>(p.MutedCategoriesJson, []),
        p.UpdatedAt);
}

public sealed class DeliveryMonitoringService
{
    private readonly INotifyRepository repo;

    public DeliveryMonitoringService(INotifyRepository repo) => this.repo = repo;

    public async Task<IReadOnlyCollection<DeliveryJobDto>> ListDeliveriesAsync(string tenantId, string? status, string? actionType, int limit, CancellationToken ct)
    {
        var rows = await repo.ListDeliveryJobsAsync(tenantId, status, actionType, Math.Clamp(limit, 1, 200), ct);
        return rows.Select(ToJobDto).ToArray();
    }

    public async Task<NotifyResult<DeliveryJobDto>> RetryDeliveryAsync(string tenantId, string actorId, Guid jobId, CancellationToken ct)
    {
        var job = await repo.GetDeliveryJobAsync(tenantId, jobId, ct);
        if (job is null)
            return NotifyResult<DeliveryJobDto>.Fail("DELIVERY_NOT_FOUND", "Delivery job not found.");

        if (job.Status is not (NotifyConstants.JobStatuses.Failed or NotifyConstants.JobStatuses.Retrying))
            return NotifyResult<DeliveryJobDto>.Fail("INVALID_RETRY_STATE", "Only failed or retrying deliveries can be retried.");

        job.Status = NotifyConstants.JobStatuses.Pending;
        job.AttemptCount = 0;
        job.NextAttemptAt = DateTime.UtcNow;
        job.LastError = null;
        job.UpdatedAt = DateTime.UtcNow;

        await repo.UpdateDeliveryJobAsync(job, ct);
        await repo.AddAuditLogAsync(ApplicationRegistryService.Audit(tenantId, actorId, "DELIVERY_RETRY_REQUESTED", "DELIVERY_JOB", job.Id.ToString(), new { job.ActionType }), ct);
        return NotifyResult<DeliveryJobDto>.Ok(ToJobDto(job));
    }

    public async Task<IReadOnlyCollection<AuditLogDto>> ListAuditLogsAsync(string tenantId, int limit, CancellationToken ct)
    {
        var rows = await repo.ListAuditLogsAsync(tenantId, Math.Clamp(limit, 1, 200), ct);
        return rows.Select(a => new AuditLogDto(
            a.Id, a.TenantId, a.ActorId, a.Action, a.EntityType, a.EntityId,
            NotifyJson.ParseOrEmptyObject(a.DetailsJson), a.CreatedAt)).ToArray();
    }

    public Task<UsageSummaryDto> GetUsageAsync(string tenantId, CancellationToken ct)
        => repo.GetUsageSummaryAsync(tenantId, DateTime.UtcNow.AddDays(-30), ct);

    private static DeliveryJobDto ToJobDto(DeliveryJob j) => new(
        j.Id, j.TenantId, j.PublishedEventId, j.RuleId, j.ConnectionId,
        j.ActionType, j.TargetType, j.TargetValue, j.RecipientEmail,
        j.Status, j.AttemptCount, j.MaxAttempts, j.NextAttemptAt,
        j.LastStatusCode, j.LastError, j.ProviderMessageId, j.CreatedAt, j.CompletedAt);
}
