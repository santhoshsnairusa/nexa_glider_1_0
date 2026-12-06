using NexaService.Application.Features.Auth.DTOs;

namespace NexaService.Application.Features.Auth.Interfaces;

public interface ILoginRepository
{
    Task<LoginRecord?> FindByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task UpdateLastLoginAsync(string userId, DateTime lastLoginAt, CancellationToken cancellationToken = default);
    Task RecordLoginAuditAsync(string? userId, string action, DateTime occurredAt, CancellationToken cancellationToken = default);
    async Task<EmailLookupRecord?> LookupEmailAuthMethodsAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        var user = await FindByEmailAsync(normalizedEmail, cancellationToken);
        if (user is null || !string.Equals(user.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            return null;
        return new EmailLookupRecord(
            !string.IsNullOrWhiteSpace(user.PasswordHash),
            Array.Empty<string>());
    }
}

public sealed record EmailLookupRecord(
    bool HasPassword,
    IReadOnlyCollection<string> LinkedProviders);

public sealed record LoginRecord(
    string Id,
    string UserNumber,
    string Email,
    string? DisplayName,
    string? PasswordHash,
    string Status,
    int AuthVersion);
