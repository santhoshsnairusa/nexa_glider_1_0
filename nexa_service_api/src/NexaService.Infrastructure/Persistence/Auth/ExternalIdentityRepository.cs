using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class ExternalIdentityRepository : IExternalIdentityRepository
{
    private readonly AuthDbContext db;

    public ExternalIdentityRepository(AuthDbContext db)
    {
        this.db = db;
    }

    public async Task<ExternalLoginResponse?> AuthenticateAsync(
        ExternalLoginRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var existingIdentity = await db.ExternalIdentities
                .SingleOrDefaultAsync(identity =>
                    identity.Provider == request.Provider &&
                    identity.ProviderSubject == request.ProviderSubject,
                    cancellationToken);

            if (existingIdentity is not null)
            {
                var existingUser = await db.Users
                    .SingleOrDefaultAsync(user => user.Id == existingIdentity.UserId, cancellationToken);
                if (existingUser is null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return null;
                }

                var now = DateTime.UtcNow;
                existingIdentity.LastLoginAt = now;
                existingIdentity.ProviderEmail = request.Email;
                existingIdentity.ProviderDisplayName = request.DisplayName;
                existingUser.LastLoginAt = now;
                existingUser.UpdatedAt = now;
                db.AuditLogs.Add(new AuditLog
                {
                    Id = Guid.NewGuid().ToString(),
                    UserId = existingUser.Id,
                    ActorUserId = existingUser.Id,
                    ApplicationId = null,
                    EventType = "EXTERNAL_LOGIN_SUCCESS",
                    Action = "EXTERNAL_LOGIN",
                    ResourceType = "EXTERNAL_IDENTITY",
                    ResourceId = existingIdentity.Id,
                    IpAddress = null,
                    UserAgent = null,
                    Metadata = null,
                    CreatedAt = now
                });
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return new ExternalLoginResponse(
                    existingUser.Id,
                    existingUser.UserNumber,
                    existingUser.Email,
                    existingUser.Status,
                    existingUser.AuthVersion,
                    false,
                    null,
                    null,
                    null);
            }

            var email = request.Email!;
            var existingEmailUser = await db.Users
                .AsNoTracking()
                .SingleOrDefaultAsync(user => user.Email == email, cancellationToken);

            if (existingEmailUser is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return null;
            }

            var nowForCreate = DateTime.UtcNow;
            var userId = Guid.NewGuid().ToString();
            var userNumber = GenerateUserNumber();

            Guid? userTypeId = null;
            var defaultCode = Environment.GetEnvironmentVariable("DEFAULT_USER_TYPE_CODE")?.Trim();
            if (string.IsNullOrWhiteSpace(defaultCode))
            {
                defaultCode = "GUEST";
            }

            var category = await db.LookupCategories
                .AsNoTracking()
                .SingleOrDefaultAsync(value => value.Code == "USER_TYPE", cancellationToken);
            if (category is not null)
            {
                userTypeId = await db.LookupValues
                    .AsNoTracking()
                    .Where(value => value.CategoryId == category.Id && value.Code == defaultCode && value.IsActive)
                    .Select(value => (Guid?)value.Id)
                    .SingleOrDefaultAsync(cancellationToken);
            }

            db.Users.Add(new User
            {
                Id = userId,
                UserNumber = userNumber,
                Email = email,
                PasswordHash = null,
                FirstName = request.GivenName,
                LastName = request.FamilyName,
                DisplayName = request.DisplayName,
                ProfileImageUrl = request.ProfileImageUrl,
                Status = "PENDING",
                AuthVersion = 0,
                EmailVerified = null,
                CreatedAt = nowForCreate,
                UpdatedAt = nowForCreate,
                LastLoginAt = nowForCreate,
                UserTypeId = userTypeId
            });

            db.ExternalIdentities.Add(new ExternalIdentity
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                Provider = request.Provider,
                ProviderSubject = request.ProviderSubject,
                ProviderEmail = email,
                ProviderDisplayName = request.DisplayName,
                CreatedAt = nowForCreate,
                LastLoginAt = nowForCreate
            });

            db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                ActorUserId = null,
                ApplicationId = null,
                EventType = "EXTERNAL_LOGIN_REGISTERED",
                Action = "REGISTER_EXTERNAL",
                ResourceType = "USER",
                ResourceId = userId,
                IpAddress = null,
                UserAgent = null,
                Metadata = null,
                CreatedAt = nowForCreate
            });

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new ExternalLoginResponse(
                userId,
                userNumber,
                email,
                "PENDING",
                0,
                true,
                null,
                null,
                null);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static string GenerateUserNumber()
    {
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var result = new StringBuilder("NEX-", 20);
        Span<byte> random = stackalloc byte[16];
        RandomNumberGenerator.Fill(random);
        for (var i = 0; i < 16; i++)
        {
            result.Append(chars[random[i] % chars.Length]);
        }
        return result.ToString();
    }
}
