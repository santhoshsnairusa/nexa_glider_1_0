using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class AuthRegistrationRepository : IRegistrationRepository
{
    private readonly AuthDbContext db;

    public AuthRegistrationRepository(AuthDbContext db)
    {
        this.db = db;
    }

    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default)
    {
        return db.Users.AnyAsync(user => user.Email == email, cancellationToken);
    }

    public async Task<RegisterUserResponse?> RegisterAsync(
        RegisterUserRequest request,
        string normalizedEmail,
        string passwordHash,
        string userNumber,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var identityApplication = await db.Applications
                .SingleOrDefaultAsync(application => application.ApplicationCode == "NEX-IDENTITY", cancellationToken);
            if (identityApplication is null)
            {
                throw new InvalidOperationException("IdentityApplicationNotSeeded");
            }

            var standardRole = await db.Roles
                .SingleOrDefaultAsync(role => role.ApplicationId == identityApplication.Id && role.Code == "USER", cancellationToken);
            if (standardRole is null)
            {
                throw new InvalidOperationException("DefaultUserRoleNotSeeded");
            }

            var defaultUserTypeCode = Environment.GetEnvironmentVariable("DEFAULT_USER_TYPE_CODE")?.Trim();
            if (string.IsNullOrWhiteSpace(defaultUserTypeCode))
            {
                defaultUserTypeCode = "GUEST";
            }

            var category = await db.LookupCategories
                .SingleOrDefaultAsync(value => value.Code == "USER_TYPE", cancellationToken);

            Guid? userTypeId = null;
            if (category is not null)
            {
                userTypeId = await db.LookupValues
                    .Where(value => value.CategoryId == category.Id && value.Code == defaultUserTypeCode && value.IsActive)
                    .Select(value => (Guid?)value.Id)
                    .SingleOrDefaultAsync(cancellationToken);
            }

            var now = DateTime.UtcNow;
            var userId = Guid.NewGuid().ToString();

            db.Users.Add(new User
            {
                Id = userId,
                UserNumber = userNumber,
                Email = normalizedEmail,
                PasswordHash = passwordHash,
                FirstName = request.FirstName,
                LastName = request.LastName,
                DisplayName = request.DisplayName,
                Status = "ACTIVE",
                AuthVersion = 0,
                CreatedAt = now,
                UpdatedAt = now,
                EmailVerified = null,
                UserTypeId = userTypeId
            });

            await db.SaveChangesAsync(cancellationToken);

            db.UserRoles.Add(new UserRole
            {
                UserId = userId,
                ApplicationId = identityApplication.Id,
                RoleId = standardRole.Id
            });

            db.UserApplicationAccess.Add(new UserApplicationAccess
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                ApplicationId = identityApplication.Id,
                Status = "ACTIVE",
                GrantedBy = null,
                GrantedAt = now,
                RevokedBy = null,
                RevokedAt = null,
                CreatedAt = now,
                UpdatedAt = now
            });

            db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                ActorUserId = null,
                ApplicationId = identityApplication.Id,
                EventType = "USER_REGISTERED",
                Action = "REGISTER_LOCAL",
                ResourceType = "USER",
                ResourceId = userId,
                IpAddress = null,
                UserAgent = null,
                Metadata = null,
                CreatedAt = now
            });

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new RegisterUserResponse(userId, userNumber, normalizedEmail, "ACTIVE", false);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            if (await EmailExistsAsync(normalizedEmail, cancellationToken))
            {
                return null;
            }
            throw;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
