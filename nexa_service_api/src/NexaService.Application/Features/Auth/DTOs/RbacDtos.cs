namespace NexaService.Application.Features.Auth.DTOs;

public sealed record RoleDto(string Id, string Code, string Name, string? Description, string Scope, bool IsActive, string? ApplicationId, IReadOnlyCollection<string> Permissions);

public sealed record RoleAssignmentDto(string Id, string UserId, string RoleId, string RoleCode, string ScopeType, string? TenantId, string? SubscriptionId, string? ApplicationId, DateTime EffectiveAt, DateTime? ExpiresAt, string Status);

public sealed record AssignRoleRequest(string RoleId, string ScopeType, string? TenantId, string? SubscriptionId, string? ApplicationId, DateTime? EffectiveAt, DateTime? ExpiresAt, string? Reason);

public sealed record RevokeRoleRequest(string? Reason);

public sealed record EffectivePermissionsDto(bool Active, IReadOnlyCollection<string> Permissions, IReadOnlyCollection<RoleAssignmentDto> Roles);
