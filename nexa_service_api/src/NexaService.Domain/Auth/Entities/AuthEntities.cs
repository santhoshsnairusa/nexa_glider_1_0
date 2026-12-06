namespace NexaService.Domain.Auth.Entities;

public sealed class AuthAccount
{
    public required string Id { get; init; }
    public required string UserNumber { get; init; }
    public required string Email { get; init; }
    public string? PasswordHash { get; init; }
    public string? DisplayName { get; init; }
    public required string Status { get; init; }
    public int AuthVersion { get; init; }
}

public sealed class ExternalIdentityLink
{
    public required string Id { get; init; }
    public required string UserId { get; init; }
    public required string Provider { get; init; }
    public required string ProviderSubject { get; init; }
}

public sealed class RefreshSession
{
    public required string Id { get; init; }
    public required string UserId { get; init; }
    public required string ApplicationId { get; init; }
    public required DateTime ExpiresAt { get; init; }
    public DateTime? RevokedAt { get; init; }
    public string? ReplacesTokenId { get; init; }
    public string? ReplacedByTokenId { get; init; }
}
