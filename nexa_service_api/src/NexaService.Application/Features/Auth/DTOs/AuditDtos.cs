namespace NexaService.Application.Features.Auth.DTOs;

public sealed record AuditEntryDto(
    string Id,
    string? UserId,
    string? ActorUserId,
    string? ApplicationId,
    string EventType,
    string Action,
    string? ResourceType,
    string? ResourceId,
    string? IpAddress,
    string? UserAgent,
    string? Metadata,
    DateTime CreatedAt,
    string CorrelationId);

public sealed record AuditSearchRequest(
    string? UserId,
    string? ActorUserId,
    string? ApplicationId,
    string? TenantId,
    string? EventType,
    string? Outcome,
    DateTime? FromUtc,
    DateTime? ToUtc,
    int Page,
    int PageSize);

public sealed record AuditWriteRequest(
    string EventType,
    string Action,
    string? UserId,
    string? ActorUserId,
    string? ApplicationId,
    string? TenantId,
    string? ResourceType,
    string? ResourceId,
    string? Outcome,
    string? IpAddress,
    string? UserAgent,
    string? CorrelationId,
    IReadOnlyDictionary<string, string?>? Metadata);
