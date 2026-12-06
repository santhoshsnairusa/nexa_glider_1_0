using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class VerificationRepository : IVerificationRepository
{
    private readonly AuthDbContext db;

    public VerificationRepository(AuthDbContext db)
    {
        this.db = db;
    }

    public Task<bool> UserExistsAsync(string email, CancellationToken cancellationToken = default)
    {
        return db.Users.AnyAsync(user => user.Email == email, cancellationToken);
    }

    public async Task<bool> CreatePasswordResetTokenAsync(string email, string tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default)
    {
        await db.VerificationTokens
            .Where(token => token.Identifier == email && token.Type == "PASSWORD_RESET")
            .ExecuteDeleteAsync(cancellationToken);

        db.VerificationTokens.Add(new VerificationToken
        {
            Id = Guid.NewGuid().ToString(),
            Identifier = email,
            Token = tokenHash,
            Expires = expiresAt,
            Type = "PASSWORD_RESET"
        });

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> CreateEmailVerificationTokenAsync(string email, string tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default)
    {
        await db.VerificationTokens
            .Where(token => token.Identifier == email && token.Type == "EMAIL_VERIFICATION")
            .ExecuteDeleteAsync(cancellationToken);

        db.VerificationTokens.Add(new VerificationToken
        {
            Id = Guid.NewGuid().ToString(),
            Identifier = email,
            Token = tokenHash,
            Expires = expiresAt,
            Type = "EMAIL_VERIFICATION"
        });

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<string?> ConsumePasswordResetAsync(string email, string tokenHash, string newPasswordHash, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var token = await db.VerificationTokens
            .SingleOrDefaultAsync(value =>
                value.Identifier == email &&
                value.Token == tokenHash &&
                value.Type == "PASSWORD_RESET",
                cancellationToken);

        if (token is null || token.Expires <= DateTime.UtcNow)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var consumed = await db.VerificationTokens
            .Where(value =>
                value.Id == token.Id &&
                value.Identifier == email &&
                value.Token == tokenHash &&
                value.Type == "PASSWORD_RESET" &&
                value.Expires > DateTime.UtcNow)
            .ExecuteDeleteAsync(cancellationToken);

        if (consumed != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var user = await db.Users.SingleOrDefaultAsync(value => value.Email == email, cancellationToken);
        if (user is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var now = DateTime.UtcNow;
        user.PasswordHash = newPasswordHash;
        user.AuthVersion += 1;
        user.UpdatedAt = now;

        await db.RefreshTokens
            .Where(value => value.UserId == user.Id && value.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.RevokedAt, now), cancellationToken);

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            ActorUserId = user.Id,
            ApplicationId = null,
            EventType = "PASSWORD_RESET",
            Action = "RESET",
            ResourceType = "USER",
            ResourceId = user.Id,
            IpAddress = null,
            UserAgent = null,
            Metadata = null,
            CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return user.Id;
    }

    public async Task<bool> VerifyEmailAsync(string email, string tokenHash, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var token = await db.VerificationTokens
            .SingleOrDefaultAsync(value =>
                value.Identifier == email &&
                value.Token == tokenHash &&
                value.Type == "EMAIL_VERIFICATION",
                cancellationToken);

        if (token is null || token.Expires <= DateTime.UtcNow)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var consumed = await db.VerificationTokens
            .Where(value => value.Id == token.Id && value.Expires > DateTime.UtcNow)
            .ExecuteDeleteAsync(cancellationToken);
        if (consumed != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var user = await db.Users.SingleOrDefaultAsync(value => value.Email == email, cancellationToken);
        if (user is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var now = DateTime.UtcNow;
        user.EmailVerified = now;
        user.UpdatedAt = now;
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            ActorUserId = user.Id,
            ApplicationId = null,
            EventType = "EMAIL_VERIFIED",
            Action = "VERIFY",
            ResourceType = "USER",
            ResourceId = user.Id,
            IpAddress = null,
            UserAgent = null,
            Metadata = null,
            CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
