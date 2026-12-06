using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NexaService.Application.Features.Auth.Interfaces;
using NexaService.Infrastructure.Persistence.Auth;

namespace NexaService.Infrastructure.Authentication;

public sealed class AuthTokenService : ITokenService
{
    private readonly AuthDbContext db;
    private readonly TokenOptions options;

    public AuthTokenService(AuthDbContext db, TokenOptions options)
    {
        this.db = db;
        this.options = options;
    }

    public async Task<IssuedTokens?> IssueAsync(string userId, string applicationCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.SigningKey) || EncodingSize(options.SigningKey) < 32)
        {
            throw new InvalidOperationException("JWT signing key is not configured.");
        }

        var application = await db.Applications
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.ApplicationCode == applicationCode, cancellationToken);
        var user = await db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == userId, cancellationToken);

        if (application is null || application.Status != "ACTIVE" ||
            user is null || user.Status != "ACTIVE")
        {
            return null;
        }

        var access = await db.UserApplicationAccess
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.UserId == userId && value.ApplicationId == application.Id, cancellationToken);
        if (access is null || access.Status != "ACTIVE")
        {
            return null;
        }

        var now = DateTime.UtcNow;
        var roleCodes = await db.UserRoles
            .AsNoTracking()
            .Where(value => value.UserId == userId && value.ApplicationId == application.Id)
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id, (assignment, role) => role)
            .Where(role => role.IsActive)
            .Join(db.RolePermissions, role => role.Id, rolePermission => rolePermission.RoleId, (role, rolePermission) => rolePermission)
            .Join(db.Permissions, rolePermission => rolePermission.PermissionId, permission => permission.Id, (rolePermission, permission) => permission.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        var legacyRoleCodes = await db.UserRoles
            .AsNoTracking()
            .Where(value => value.UserId == userId && value.ApplicationId == application.Id)
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id, (assignment, role) => role.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        var scopedRoles = await db.UserRoleAssignments
            .AsNoTracking()
            .Where(value => value.UserId == userId &&
                            value.Status == "ACTIVE" &&
                            value.RevokedAt == null &&
                            value.EffectiveAt <= now &&
                            (value.ExpiresAt == null || value.ExpiresAt > now))
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id, (assignment, role) => role)
            .Where(role => role.IsActive)
            .ToListAsync(cancellationToken);

        foreach (var role in scopedRoles)
        {
            if (!legacyRoleCodes.Contains(role.Code))
            {
                legacyRoleCodes.Add(role.Code);
            }
            roleCodes.AddRange(await db.RolePermissions
                .AsNoTracking()
                .Where(value => value.RoleId == role.Id)
                .Join(db.Permissions, rolePermission => rolePermission.PermissionId, permission => permission.Id, (rolePermission, permission) => permission.Code)
                .ToListAsync(cancellationToken));
        }

        var plainRefreshToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var refreshTokenHash = BCrypt.Net.BCrypt.HashPassword(plainRefreshToken, 10);
        var refreshTokenId = Guid.NewGuid().ToString();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = refreshTokenId,
            TokenHash = refreshTokenHash,
            UserId = userId,
            ApplicationId = application.Id,
            ExpiresAt = now.AddDays(options.RefreshTokenLifetimeDays),
            RevokedAt = null,
            ReplacesTokenId = null,
            ReplacedByTokenId = null,
            CreatedAt = now
        });
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            ActorUserId = userId,
            ApplicationId = application.Id,
            EventType = "TOKEN_ISSUED",
            Action = "ISSUE",
            ResourceType = "REFRESH_TOKEN",
            ResourceId = refreshTokenId,
            IpAddress = null,
            UserAgent = null,
            Metadata = null,
            CreatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId),
            new Claim("userNumber", user.UserNumber),
            new Claim("applicationId", application.Id),
            new Claim("applicationCode", application.ApplicationCode),
            new Claim("authVersion", user.AuthVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim("roles", string.Join(" ", legacyRoleCodes.Distinct())),
            new Claim("permissions", string.Join(" ", roleCodes.Distinct()))
        };

        var key = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(options.SigningKey));
        key.KeyId = null;
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = options.Issuer,
            Audience = options.Audience,
            NotBefore = now,
            Expires = now.AddMinutes(options.AccessTokenLifetimeMinutes),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };

        var handler = new JwtSecurityTokenHandler();
        var accessToken = handler.CreateEncodedJwt(descriptor);

        return new IssuedTokens(accessToken, refreshTokenId, plainRefreshToken);
    }

    public async Task<IssuedTokens?> RefreshAsync(string refreshTokenId, string refreshToken, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        if (db.Database.IsNpgsql())
        {
            await db.Database.ExecuteSqlRawAsync("SELECT \"Id\" FROM \"nexa_auth\".\"RefreshToken\" WHERE \"Id\" = {0} FOR UPDATE", new object[] { refreshTokenId }, cancellationToken);
        }

        var existing = await db.RefreshTokens
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == refreshTokenId, cancellationToken);
        if (existing is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var proofValid = BCrypt.Net.BCrypt.Verify(refreshToken, existing.TokenHash);
        if (!proofValid)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        if (existing.RevokedAt.HasValue)
        {
            await db.RefreshTokens
                .Where(value => value.UserId == existing.UserId && value.ApplicationId == existing.ApplicationId && value.RevokedAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.RevokedAt, DateTime.UtcNow), cancellationToken);
            db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid().ToString(),
                UserId = existing.UserId,
                ActorUserId = existing.UserId,
                ApplicationId = existing.ApplicationId,
                EventType = "REFRESH_TOKEN_REUSE_DETECTED",
                Action = "REUSE_DETECTED",
                ResourceType = "REFRESH_TOKEN",
                ResourceId = existing.Id,
                IpAddress = null,
                UserAgent = null,
                Metadata = null,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return null;
        }

        var now = DateTime.UtcNow;
        if (existing.ExpiresAt <= now)
        {
            await db.RefreshTokens.Where(value => value.Id == existing.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.RevokedAt, now), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return null;
        }

        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(value => value.Id == existing.UserId, cancellationToken);
        var application = await db.Applications.AsNoTracking().SingleOrDefaultAsync(value => value.Id == existing.ApplicationId, cancellationToken);
        if (user is null || user.Status != "ACTIVE" || application is null || application.Status != "ACTIVE")
        {
            await db.RefreshTokens.Where(value => value.Id == existing.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.RevokedAt, now), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return null;
        }

        await db.RefreshTokens.Where(value => value.Id == existing.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.RevokedAt, now), cancellationToken);

        var plainRefreshToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var newId = Guid.NewGuid().ToString();
        var replacement = new RefreshToken
        {
            Id = newId,
            TokenHash = BCrypt.Net.BCrypt.HashPassword(plainRefreshToken, 10),
            UserId = existing.UserId,
            ApplicationId = existing.ApplicationId,
            ExpiresAt = now.AddDays(options.RefreshTokenLifetimeDays),
            RevokedAt = null,
            ReplacesTokenId = existing.Id,
            ReplacedByTokenId = null,
            CreatedAt = now
        };
        db.RefreshTokens.Add(replacement);

        await db.RefreshTokens.Where(value => value.Id == existing.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.ReplacedByTokenId, newId), cancellationToken);
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = existing.UserId,
            ActorUserId = existing.UserId,
            ApplicationId = existing.ApplicationId,
            EventType = "TOKEN_REFRESHED",
            Action = "REFRESH",
            ResourceType = "REFRESH_TOKEN",
            ResourceId = newId,
            IpAddress = null,
            UserAgent = null,
            Metadata = null,
            CreatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var accessToken = await CreateAccessTokenAsync(existing.UserId, user, application, cancellationToken);
        return new IssuedTokens(accessToken, newId, plainRefreshToken);
    }

    public async Task<bool> RevokeAsync(string refreshTokenId, string? userId, string? refreshToken, CancellationToken cancellationToken = default)
    {
        var token = await db.RefreshTokens.SingleOrDefaultAsync(value => value.Id == refreshTokenId, cancellationToken);
        if (token is null)
        {
            return false;
        }

        var sessionMatches = userId == token.UserId;
        var proofMatches = !string.IsNullOrEmpty(refreshToken) && BCrypt.Net.BCrypt.Verify(refreshToken, token.TokenHash);
        if (!sessionMatches && !proofMatches)
        {
            return false;
        }

        if (token.RevokedAt is null)
        {
            var now = DateTime.UtcNow;
            token.RevokedAt = now;
            db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid().ToString(),
                UserId = token.UserId,
                ActorUserId = userId,
                ApplicationId = token.ApplicationId,
                EventType = "TOKEN_REVOKED",
                Action = "REVOKE",
                ResourceType = "REFRESH_TOKEN",
                ResourceId = token.Id,
                IpAddress = null,
                UserAgent = null,
                Metadata = null,
                CreatedAt = now
            });
            await db.SaveChangesAsync(cancellationToken);
        }
        return true;
    }

    public async Task RevokeUserFamilyAsync(string userId, string applicationId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        await db.RefreshTokens
            .Where(value => value.UserId == userId && value.ApplicationId == applicationId && value.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.RevokedAt, now), cancellationToken);

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            ActorUserId = userId,
            ApplicationId = applicationId,
            EventType = "LOGOUT",
            Action = "LOGOUT",
            ResourceType = "REFRESH_TOKEN_FAMILY",
            ResourceId = applicationId,
            IpAddress = null,
            UserAgent = null,
            Metadata = null,
            CreatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<string> CreateAccessTokenAsync(
        string userId,
        User user,
        AuthApplication application,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var roleCodes = await db.UserRoles
            .AsNoTracking()
            .Where(value => value.UserId == userId && value.ApplicationId == application.Id)
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id, (assignment, role) => role)
            .Where(role => role.IsActive)
            .Select(role => role.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        var permissionCodes = await db.UserRoles
            .AsNoTracking()
            .Where(value => value.UserId == userId && value.ApplicationId == application.Id)
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id, (assignment, role) => role)
            .Join(db.RolePermissions, role => role.Id, rolePermission => rolePermission.RoleId, (role, rolePermission) => rolePermission)
            .Join(db.Permissions, rolePermission => rolePermission.PermissionId, permission => permission.Id, (rolePermission, permission) => permission.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        var scopedAssignments = await db.UserRoleAssignments
            .AsNoTracking()
            .Where(value => value.UserId == userId &&
                            value.Status == "ACTIVE" &&
                            value.RevokedAt == null &&
                            value.EffectiveAt <= now &&
                            (value.ExpiresAt == null || value.ExpiresAt > now))
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id, (assignment, role) => role)
            .Where(role => role.IsActive)
            .ToListAsync(cancellationToken);

        foreach (var role in scopedAssignments)
        {
            if (!roleCodes.Contains(role.Code)) roleCodes.Add(role.Code);
            var scopedPermissionCodes = await db.RolePermissions
                .AsNoTracking()
                .Where(value => value.RoleId == role.Id)
                .Join(db.Permissions, rolePermission => rolePermission.PermissionId, permission => permission.Id, (rolePermission, permission) => permission.Code)
                .ToListAsync(cancellationToken);
            permissionCodes.AddRange(scopedPermissionCodes);
        }

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId),
            new Claim("userNumber", user.UserNumber),
            new Claim("applicationId", application.Id),
            new Claim("applicationCode", application.ApplicationCode),
            new Claim("authVersion", user.AuthVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim("roles", string.Join(" ", roleCodes.Distinct())),
            new Claim("permissions", string.Join(" ", permissionCodes.Distinct()))
        };

        var key = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(options.SigningKey));
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = options.Issuer,
            Audience = options.Audience,
            NotBefore = now,
            Expires = now.AddMinutes(options.AccessTokenLifetimeMinutes),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };

        return new JwtSecurityTokenHandler().CreateEncodedJwt(descriptor);
    }

    private static int EncodingSize(string value) => System.Text.Encoding.UTF8.GetByteCount(value);
}
