using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class AuthLoginRepository : ILoginRepository
{
    private readonly AuthDbContext db;

    public AuthLoginRepository(AuthDbContext db)
    {
        this.db = db;
    }

    public async Task<LoginRecord?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var user = await db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(record => record.Email.ToLower() == normalized, cancellationToken);

        return user is null
            ? null
            : new LoginRecord(
                user.Id,
                user.UserNumber,
                user.Email,
                user.DisplayName,
                user.PasswordHash,
                user.Status,
                user.AuthVersion);
    }

    public async Task<EmailLookupRecord?> LookupEmailAuthMethodsAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        var user = await db.Users
            .AsNoTracking()
            .Where(record => record.Email.ToLower() == normalizedEmail && record.Status == "ACTIVE")
            .Select(record => new { record.Id, HasPassword = record.PasswordHash != null && record.PasswordHash != "" })
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null)
            return null;

        var providers = await db.ExternalIdentities
            .AsNoTracking()
            .Where(ext => ext.UserId == user.Id)
            .Select(ext => ext.Provider)
            .Distinct()
            .ToListAsync(cancellationToken);

        return new EmailLookupRecord(user.HasPassword, providers);
    }

    public async Task UpdateLastLoginAsync(string userId, DateTime lastLoginAt, CancellationToken cancellationToken = default)
    {
        await db.Users
            .Where(user => user.Id == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.LastLoginAt, lastLoginAt), cancellationToken);
    }

    public async Task RecordLoginAuditAsync(string? userId, string action, DateTime occurredAt, CancellationToken cancellationToken = default)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            ActorUserId = userId,
            ApplicationId = null,
            EventType = action,
            Action = action,
            ResourceType = "USER",
            ResourceId = userId,
            IpAddress = null,
            UserAgent = null,
            Metadata = null,
            CreatedAt = occurredAt
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}
