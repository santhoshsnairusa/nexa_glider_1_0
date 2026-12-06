using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class AccountRepository : IAccountRepository
{
    private readonly AuthDbContext db;

    public AccountRepository(AuthDbContext db)
    {
        this.db = db;
    }

    public async Task<AuthProfileDto?> GetProfileAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(value => value.Id == userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var identities = await db.ExternalIdentities
            .AsNoTracking()
            .Where(value => value.UserId == userId)
            .Select(value => new ExternalIdentityDto(value.Id, value.Provider, value.ProviderEmail, value.ProviderDisplayName, value.LastLoginAt))
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var assignmentRows = await db.UserRoleAssignments
            .AsNoTracking()
            .Where(value => value.UserId == userId && value.Status == "ACTIVE" && value.RevokedAt == null && value.EffectiveAt <= now && (value.ExpiresAt == null || value.ExpiresAt > now))
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id, (assignment, role) => new { assignment, role })
            .ToListAsync(cancellationToken);

        var roleAssignments = assignmentRows.Select(row => new RoleAssignmentDto(
            row.assignment.Id.ToString(), row.assignment.UserId, row.assignment.RoleId, row.role.Code,
            row.assignment.ScopeType, row.assignment.TenantId?.ToString(), row.assignment.SubscriptionId,
            row.assignment.ApplicationId, row.assignment.EffectiveAt, row.assignment.ExpiresAt, row.assignment.Status)).ToList();

        var permissions = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in assignmentRows.Where(row => row.role.IsActive && row.role.Scope == row.assignment.ScopeType))
        {
            var tenantValid = row.assignment.ScopeType != "TENANT" ||
                (row.assignment.TenantId.HasValue && await db.TenantUsers.AnyAsync(value => value.TenantId == row.assignment.TenantId && value.UserId == userId && value.Status == "ACTIVE", cancellationToken));
            var applicationValid = row.assignment.ScopeType != "APPLICATION" ||
                (row.assignment.ApplicationId is not null && await db.UserApplicationAccess.AnyAsync(value => value.UserId == userId && value.ApplicationId == row.assignment.ApplicationId && value.Status == "ACTIVE", cancellationToken));
            if (!tenantValid || !applicationValid) continue;

            var codes = await db.RolePermissions
                .AsNoTracking()
                .Where(value => value.RoleId == row.role.Id)
                .Join(db.Permissions, link => link.PermissionId, permission => permission.Id, (link, permission) => permission.Code)
                .ToListAsync(cancellationToken);
            foreach (var code in codes) permissions.Add(code);
        }

        return new AuthProfileDto(
            user.Id, user.UserNumber, user.Email, user.FirstName, user.LastName, user.DisplayName,
            user.ProfileImageUrl, user.Status, user.EmailVerified, user.LastLoginAt,
            identities, roleAssignments, permissions.ToArray());
    }

    public async Task<bool> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.SingleOrDefaultAsync(value => value.Id == userId, cancellationToken);
        if (user is null) return false;

        var now = DateTime.UtcNow;
        user.FirstName = request.FirstName;
        user.LastName = request.LastName;
        user.DisplayName = request.DisplayName;
        user.ProfileImageUrl = request.ProfileImageUrl;
        user.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(), UserId = userId, ActorUserId = userId, ApplicationId = null,
            EventType = "PROFILE_UPDATED", Action = "UPDATE_PROFILE", ResourceType = "USER", ResourceId = userId,
            IpAddress = null, UserAgent = null, Metadata = null, CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> ChangePasswordAsync(string userId, string currentPasswordHash, string newPasswordHash, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = await db.Users.SingleOrDefaultAsync(value => value.Id == userId, cancellationToken);
        if (user is null || user.PasswordHash != currentPasswordHash)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var now = DateTime.UtcNow;
        user.PasswordHash = newPasswordHash;
        user.AuthVersion += 1;
        user.UpdatedAt = now;
        await db.RefreshTokens.Where(value => value.UserId == userId && value.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.RevokedAt, now), cancellationToken);
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(), UserId = userId, ActorUserId = userId, ApplicationId = null,
            EventType = "PASSWORD_CHANGED", Action = "CHANGE_PASSWORD", ResourceType = "USER", ResourceId = userId,
            IpAddress = null, UserAgent = null, Metadata = null, CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RequestEmailChangeAsync(string userId, string newEmail, string verificationTokenHash, DateTime expiresAt, CancellationToken cancellationToken = default)
    {
        if (await db.Users.AnyAsync(value => value.Email == newEmail && value.Id != userId, cancellationToken))
        {
            return false;
        }

        var user = await db.Users.SingleOrDefaultAsync(value => value.Id == userId, cancellationToken);
        if (user is null) return false;

        await db.VerificationTokens
            .Where(value => value.Identifier == user.Email && value.Type == "EMAIL_CHANGE")
            .ExecuteDeleteAsync(cancellationToken);

        db.VerificationTokens.Add(new VerificationToken
        {
            Id = Guid.NewGuid().ToString(),
            Identifier = user.Email,
            Token = verificationTokenHash,
            Expires = expiresAt,
            Type = "EMAIL_CHANGE"
        });

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(), UserId = userId, ActorUserId = userId, ApplicationId = null,
            EventType = "EMAIL_CHANGE_REQUESTED", Action = "REQUEST_EMAIL_CHANGE", ResourceType = "USER", ResourceId = userId,
            IpAddress = null, UserAgent = null, Metadata = null, CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<PagedUserSearchResultDto> SearchUsersAsync(UserSearchRequest request, CancellationToken cancellationToken = default)
    {
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            var text = request.Query.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            var pattern = $"%{text}%";
            query = query.Where(value => EF.Functions.ILike(value.Email, pattern, "\\") ||
                EF.Functions.ILike(value.UserNumber, pattern, "\\") ||
                (value.DisplayName != null && EF.Functions.ILike(value.DisplayName, pattern, "\\")) ||
                (value.FirstName != null && EF.Functions.ILike(value.FirstName, pattern, "\\")) ||
                (value.LastName != null && EF.Functions.ILike(value.LastName, pattern, "\\")) ||
                EF.Functions.ILike((value.FirstName ?? "") + " " + (value.LastName ?? ""), pattern, "\\"));
        }
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            query = query.Where(value => value.Status == request.Status);
        }

        var orderedQuery = request.Sort?.ToLowerInvariant() switch
        {
            "email" => request.Direction?.Equals("desc", StringComparison.OrdinalIgnoreCase) == true ? query.OrderByDescending(value => value.Email) : query.OrderBy(value => value.Email),
            "status" => request.Direction?.Equals("desc", StringComparison.OrdinalIgnoreCase) == true ? query.OrderByDescending(value => value.Status) : query.OrderBy(value => value.Status),
            "lastlogin" => request.Direction?.Equals("desc", StringComparison.OrdinalIgnoreCase) == true ? query.OrderByDescending(value => value.LastLoginAt) : query.OrderBy(value => value.LastLoginAt),
            _ => request.Direction?.Equals("desc", StringComparison.OrdinalIgnoreCase) == true ? query.OrderByDescending(value => value.CreatedAt) : query.OrderBy(value => value.CreatedAt)
        };

        query = orderedQuery.ThenBy(value => value.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var users = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var result = new List<UserSearchResultDto>(users.Count);
        foreach (var user in users)
        {
            var legacyRoles = await db.UserRoles
                .AsNoTracking()
                .Where(value => value.UserId == user.Id)
                .Join(db.Roles, assignment => assignment.RoleId, role => role.Id, (assignment, role) => role.Code)
                .ToListAsync(cancellationToken);

            var scopedRoles = await db.UserRoleAssignments
                .AsNoTracking()
                .Where(value => value.UserId == user.Id && value.Status == "ACTIVE" && value.RevokedAt == null)
                .Join(db.Roles, assignment => assignment.RoleId, role => role.Id, (assignment, role) => role.Code)
                .ToListAsync(cancellationToken);

            var roles = legacyRoles.Concat(scopedRoles).Distinct(StringComparer.Ordinal).OrderBy(value => value).ToArray();
            result.Add(new UserSearchResultDto(user.Id, user.UserNumber, user.Email, user.DisplayName, user.Status, user.LastLoginAt, roles));
        }

        return new PagedUserSearchResultDto(result, request.Page, request.PageSize, totalCount);
    }

    public async Task<bool> SetUserStatusAsync(string actorId, string userId, string status, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var actor = await db.Users.AsNoTracking().SingleOrDefaultAsync(value => value.Id == actorId, cancellationToken);
        var target = await db.Users.SingleOrDefaultAsync(value => value.Id == userId, cancellationToken);
        if (actor is null || actor.Status != "ACTIVE" || target is null || actorId == userId)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var oldStatus = target.Status;
        target.Status = status;
        target.AuthVersion += 1;
        target.UpdatedAt = DateTime.UtcNow;

        await db.RefreshTokens.Where(value => value.UserId == userId && value.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.RevokedAt, DateTime.UtcNow), cancellationToken);

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(), UserId = userId, ActorUserId = actorId, ApplicationId = null,
            EventType = "USER_STATUS_CHANGED", Action = "UPDATE_USER", ResourceType = "USER", ResourceId = userId,
            IpAddress = null, UserAgent = null, Metadata = $"{{\"oldStatus\":\"{oldStatus}\",\"newStatus\":\"{status}\"}}",
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<AdminCreateUserResponse?> CreateUserAsync(string actorId, AdminCreateUserRequest request, string passwordHash, string initialPassword, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var actor = await db.Users.AsNoTracking().SingleOrDefaultAsync(value => value.Id == actorId, cancellationToken);
        if (actor is null || actor.Status != "ACTIVE" || await db.Users.AnyAsync(value => value.Email == request.Email, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var identityApplication = await db.Applications.AsNoTracking()
            .SingleOrDefaultAsync(value => value.ApplicationCode == "NEX-IDENTITY", cancellationToken);
        var userRole = identityApplication is null
            ? null
            : await db.Roles.AsNoTracking().SingleOrDefaultAsync(value => value.ApplicationId == identityApplication.Id && value.Code == "USER" && value.IsActive, cancellationToken);
        if (identityApplication is null || userRole is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var now = DateTime.UtcNow;
        var userId = Guid.NewGuid().ToString();
        var userNumber = GenerateUserNumber();

        var defaultTypeCategory = await db.LookupCategories.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Code == "USER_TYPE", cancellationToken);
        Guid? userTypeId = null;
        if (defaultTypeCategory is not null)
        {
            var defaultCode = Environment.GetEnvironmentVariable("DEFAULT_USER_TYPE_CODE")?.Trim();
            if (string.IsNullOrWhiteSpace(defaultCode)) defaultCode = "GUEST";
            userTypeId = await db.LookupValues.AsNoTracking()
                .Where(value => value.CategoryId == defaultTypeCategory.Id && value.Code == defaultCode && value.IsActive)
                .Select(value => (Guid?)value.Id)
                .SingleOrDefaultAsync(cancellationToken);
        }

        db.Users.Add(new User
        {
            Id = userId,
            UserNumber = userNumber,
            Email = request.Email,
            PasswordHash = passwordHash,
            FirstName = request.FirstName,
            LastName = request.LastName,
            DisplayName = request.DisplayName,
            Status = "ACTIVE",
            AuthVersion = 0,
            EmailVerified = null,
            CreatedAt = now,
            UpdatedAt = now,
            UserTypeId = userTypeId
        });

        db.UserRoles.Add(new UserRole
        {
            UserId = userId,
            ApplicationId = identityApplication.Id,
            RoleId = userRole.Id
        });

        db.UserApplicationAccess.Add(new UserApplicationAccess
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            ApplicationId = identityApplication.Id,
            Status = "ACTIVE",
            GrantedBy = actorId,
            GrantedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        });

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            ActorUserId = actorId,
            ApplicationId = identityApplication.Id,
            EventType = "USER_REGISTERED",
            Action = "REGISTER_ADMIN_GENERATED",
            ResourceType = "USER",
            ResourceId = userId,
            IpAddress = null,
            UserAgent = null,
            Metadata = null,
            CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new AdminCreateUserResponse(userId, userNumber, request.Email, "ACTIVE", initialPassword);
    }

    public async Task<bool> EditUserAsync(string actorId, string userId, AdminEditUserRequest request, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.SingleOrDefaultAsync(value => value.Id == userId, cancellationToken);
        if (user is null) return false;

        var now = DateTime.UtcNow;
        if (request.FirstName is not null) user.FirstName = request.FirstName.Trim();
        if (request.LastName is not null) user.LastName = request.LastName.Trim();
        if (request.DisplayName is not null) user.DisplayName = request.DisplayName.Trim();
        if (request.ProfileImageUrl is not null) user.ProfileImageUrl = request.ProfileImageUrl.Trim();
        user.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            ActorUserId = actorId,
            ApplicationId = null,
            EventType = "USER_PROFILE_UPDATED",
            Action = "ADMIN_UPDATE_PROFILE",
            ResourceType = "USER",
            ResourceId = userId,
            IpAddress = null,
            UserAgent = null,
            Metadata = null,
            CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> AdminResetPasswordAsync(string actorId, string userId, string passwordHash, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = await db.Users.SingleOrDefaultAsync(value => value.Id == userId, cancellationToken);
        if (user is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var now = DateTime.UtcNow;
        user.PasswordHash = passwordHash;
        user.AuthVersion += 1;
        user.UpdatedAt = now;

        await db.RefreshTokens.Where(value => value.UserId == userId && value.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.RevokedAt, now), cancellationToken);

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            ActorUserId = actorId,
            ApplicationId = null,
            EventType = "ADMIN_PASSWORD_RESET",
            Action = "RESET_PASSWORD",
            ResourceType = "USER",
            ResourceId = userId,
            IpAddress = null,
            UserAgent = null,
            Metadata = null,
            CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static string GenerateUserNumber()
    {
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var result = new char[16];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
        }
        return "NEX-" + new string(result);
    }

    public Task<string?> GetPasswordHashAsync(string userId, CancellationToken cancellationToken = default)
    {
        return db.Users.AsNoTracking()
            .Where(value => value.Id == userId)
            .Select(value => value.PasswordHash)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
