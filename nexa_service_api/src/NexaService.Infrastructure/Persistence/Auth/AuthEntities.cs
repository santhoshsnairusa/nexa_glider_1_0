namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class User
{
    public string Id { get; set; } = null!;
    public string UserNumber { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string? PasswordHash { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? DisplayName { get; set; }
    public string? ProfileImageUrl { get; set; }
    public string Status { get; set; } = "PENDING";
    public int AuthVersion { get; set; }
    public DateTime? EmailVerified { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public Guid? UserTypeId { get; set; }
}

public sealed class ExternalIdentity
{
    public string Id { get; set; } = null!;
    public string UserId { get; set; } = null!;
    public string Provider { get; set; } = null!;
    public string ProviderSubject { get; set; } = null!;
    public string? ProviderEmail { get; set; }
    public string? ProviderDisplayName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}

public sealed class AuthApplication
{
    public string Id { get; set; } = null!;
    public string ApplicationCode { get; set; } = null!;
    public string ApplicationName { get; set; } = null!;
    public string? Description { get; set; }
    public string? ApplicationUrl { get; set; }
    public string? LogoUrl { get; set; }
    public string Status { get; set; } = "ACTIVE";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class UserApplicationAccess
{
    public string Id { get; set; } = null!;
    public string UserId { get; set; } = null!;
    public string ApplicationId { get; set; } = null!;
    public string Status { get; set; } = "PENDING";
    public string? GrantedBy { get; set; }
    public DateTime? GrantedAt { get; set; }
    public string? RevokedBy { get; set; }
    public DateTime? RevokedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class AuthRole
{
    public string Id { get; set; } = null!;
    public string ApplicationId { get; set; } = null!;
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsSystemRole { get; set; }
    public string Scope { get; set; } = "APPLICATION";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class AuthPermission
{
    public string Id { get; set; } = null!;
    public string ApplicationId { get; set; } = null!;
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
}

public sealed class UserRole
{
    public string UserId { get; set; } = null!;
    public string ApplicationId { get; set; } = null!;
    public string RoleId { get; set; } = null!;
}

public sealed class RolePermission
{
    public string RoleId { get; set; } = null!;
    public string PermissionId { get; set; } = null!;
}

public sealed class RefreshToken
{
    public string Id { get; set; } = null!;
    public string TokenHash { get; set; } = null!;
    public string UserId { get; set; } = null!;
    public string ApplicationId { get; set; } = null!;
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? ReplacesTokenId { get; set; }
    public string? ReplacedByTokenId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class AuditLog
{
    public string Id { get; set; } = null!;
    public string? UserId { get; set; }
    public string? ActorUserId { get; set; }
    public string? ApplicationId { get; set; }
    public string EventType { get; set; } = null!;
    public string Action { get; set; } = null!;
    public string? ResourceType { get; set; }
    public string? ResourceId { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? Metadata { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class VerificationToken
{
    public string Id { get; set; } = null!;
    public string Identifier { get; set; } = null!;
    public string Token { get; set; } = null!;
    public DateTime Expires { get; set; }
    public string Type { get; set; } = "PASSWORD_RESET";
}

public sealed class LookupCategory
{
    public Guid Id { get; set; }
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsSystem { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class LookupValue
{
    public Guid Id { get; set; }
    public Guid CategoryId { get; set; }
    public string Code { get; set; } = null!;
    public string DisplayName { get; set; } = null!;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsDefault { get; set; }
    public bool IsSystem { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Metadata { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class LookupTranslation
{
    public Guid Id { get; set; }
    public Guid LookupValueId { get; set; }
    public string LanguageCode { get; set; } = null!;
    public string DisplayName { get; set; } = null!;
    public string? Description { get; set; }
}

public sealed class Tenant
{
    public Guid Id { get; set; }
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Status { get; set; } = "ACTIVE";
    public string? SubscriberId { get; set; }
    public string? OwnerUserId { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNotes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class TenantUser
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string UserId { get; set; } = null!;
    public string Status { get; set; } = "ACTIVE";
    public DateTime JoinedAt { get; set; }
    public DateTime? RemovedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class UserRoleAssignment
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = null!;
    public string RoleId { get; set; } = null!;
    public string ScopeType { get; set; } = null!;
    public Guid? TenantId { get; set; }
    public string? SubscriptionId { get; set; }
    public string? ApplicationId { get; set; }
    public string AssignedBy { get; set; } = null!;
    public DateTime EffectiveAt { get; set; }
    public DateTime AssignedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public string? RevokedBy { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string Status { get; set; } = "ACTIVE";
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
