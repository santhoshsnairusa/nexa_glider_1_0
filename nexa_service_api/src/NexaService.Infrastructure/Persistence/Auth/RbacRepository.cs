using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class RbacRepository : IRbacRepository
{
    private readonly AuthDbContext db;

    public RbacRepository(AuthDbContext db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyCollection<RoleDto>> ListRolesAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.Roles.AsNoTracking().ToListAsync(cancellationToken);
        var result = new List<RoleDto>(rows.Count);
        foreach (var role in rows)
        {
            var permissions = await db.RolePermissions
                .AsNoTracking()
                .Where(value => value.RoleId == role.Id)
                .Join(db.Permissions, link => link.PermissionId, permission => permission.Id, (link, permission) => permission.Code)
                .Distinct()
                .ToListAsync(cancellationToken);
            result.Add(new RoleDto(role.Id, role.Code, role.Name, role.Description, role.Scope, role.IsActive, role.ApplicationId, permissions));
        }
        return result;
    }

    public async Task<IReadOnlyCollection<RoleAssignmentDto>> ListAssignmentsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var rows = await db.UserRoleAssignments
            .AsNoTracking()
            .Where(value => value.UserId == userId)
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id, (assignment, role) => new { assignment, role })
            .ToListAsync(cancellationToken);

        return rows.Select(row => new RoleAssignmentDto(
            row.assignment.Id.ToString(),
            row.assignment.UserId,
            row.assignment.RoleId,
            row.role.Code,
            row.assignment.ScopeType,
            row.assignment.TenantId?.ToString(),
            row.assignment.SubscriptionId,
            row.assignment.ApplicationId,
            row.assignment.EffectiveAt,
            row.assignment.ExpiresAt,
            row.assignment.Status)).ToList();
    }

    public async Task<EffectivePermissionsDto> GetEffectivePermissionsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(value => value.Id == userId, cancellationToken);
        if (user is null || user.Status != "ACTIVE")
        {
            return new EffectivePermissionsDto(false, Array.Empty<string>(), Array.Empty<RoleAssignmentDto>());
        }

        var activeTenantIds = await db.TenantUsers
            .AsNoTracking()
            .Where(value => value.UserId == userId && value.Status == "ACTIVE")
            .Join(db.Tenants, membership => membership.TenantId, tenant => tenant.Id, (membership, tenant) => new { membership, tenant })
            .Where(value => value.tenant.Status == "ACTIVE")
            .Select(value => value.membership.TenantId)
            .ToListAsync(cancellationToken);

        var activeApplicationIds = await db.UserApplicationAccess
            .AsNoTracking()
            .Where(value => value.UserId == userId && value.Status == "ACTIVE")
            .Join(db.Applications, access => access.ApplicationId, application => application.Id, (access, application) => application)
            .Where(application => application.Status == "ACTIVE")
            .Select(application => application.Id)
            .ToListAsync(cancellationToken);

        var assignments = await db.UserRoleAssignments
            .AsNoTracking()
            .Where(value => value.UserId == userId &&
                            value.Status == "ACTIVE" &&
                            value.RevokedAt == null &&
                            value.EffectiveAt <= now &&
                            (value.ExpiresAt == null || value.ExpiresAt > now))
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id, (assignment, role) => new { assignment, role })
            .ToListAsync(cancellationToken);

        var permissions = new HashSet<string>(StringComparer.Ordinal);
        var effectiveRoles = new List<RoleAssignmentDto>();

        foreach (var row in assignments)
        {
            if (!row.role.IsActive || row.role.Scope != row.assignment.ScopeType)
            {
                continue;
            }

            var tenantId = row.assignment.TenantId?.ToString();
            if (row.assignment.ScopeType == "PLATFORM" &&
                (row.assignment.TenantId.HasValue || row.assignment.ApplicationId is not null || row.assignment.SubscriptionId is not null))
            {
                continue;
            }
            if (row.assignment.ScopeType == "TENANT" &&
                (!row.assignment.TenantId.HasValue || !activeTenantIds.Contains(row.assignment.TenantId.Value) || row.assignment.ApplicationId is not null || row.assignment.SubscriptionId is not null))
            {
                continue;
            }
            if (row.assignment.ScopeType == "APPLICATION" &&
                (row.assignment.ApplicationId is null || !activeApplicationIds.Contains(row.assignment.ApplicationId) || row.assignment.SubscriptionId is not null))
            {
                continue;
            }
            if (row.assignment.ScopeType == "SUBSCRIPTION")
            {
                continue;
            }

            var codes = await db.RolePermissions
                .AsNoTracking()
                .Where(value => value.RoleId == row.role.Id)
                .Join(db.Permissions, link => link.PermissionId, permission => permission.Id, (link, permission) => permission.Code)
                .ToListAsync(cancellationToken);
            foreach (var code in codes)
            {
                permissions.Add(code);
            }

            effectiveRoles.Add(new RoleAssignmentDto(
                row.assignment.Id.ToString(),
                row.assignment.UserId,
                row.assignment.RoleId,
                row.role.Code,
                row.assignment.ScopeType,
                tenantId,
                row.assignment.SubscriptionId,
                row.assignment.ApplicationId,
                row.assignment.EffectiveAt,
                row.assignment.ExpiresAt,
                row.assignment.Status));
        }

        var legacyRoles = await db.UserRoles
            .AsNoTracking()
            .Where(value => value.UserId == userId)
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id, (assignment, role) => role)
            .ToListAsync(cancellationToken);
        foreach (var role in legacyRoles.Where(role => role.IsActive))
        {
            var codes = await db.RolePermissions
                .AsNoTracking()
                .Where(value => value.RoleId == role.Id)
                .Join(db.Permissions, link => link.PermissionId, permission => permission.Id, (link, permission) => permission.Code)
                .ToListAsync(cancellationToken);
            foreach (var code in codes)
            {
                permissions.Add(code);
            }
        }

        return new EffectivePermissionsDto(true, permissions.ToArray(), effectiveRoles);
    }

    public async Task<RoleAssignmentDto?> AssignRoleAsync(string actorId, string userId, AssignRoleRequest request, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var actor = await db.Users.AsNoTracking().SingleOrDefaultAsync(value => value.Id == actorId, cancellationToken);
        var target = await db.Users.AsNoTracking().SingleOrDefaultAsync(value => value.Id == userId, cancellationToken);
        if (actor is null || actor.Status != "ACTIVE" || target is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var actorEffective = await GetEffectivePermissionsAsync(actorId, cancellationToken);
        if (!actorEffective.Permissions.Contains("USER_ASSIGN_ROLE"))
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var role = await db.Roles.AsNoTracking().SingleOrDefaultAsync(value => value.Id == request.RoleId && value.IsActive, cancellationToken);
        if (role is null || role.Scope != request.ScopeType)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var platformActor = actorEffective.Roles.Any(role => role.ScopeType == "PLATFORM");
        var effectiveApplicationId = request.ApplicationId ?? (request.ScopeType == "APPLICATION" ? role.ApplicationId : null);
        var tenantActor = request.ScopeType == "TENANT" && Guid.TryParse(request.TenantId, out var requestedTenantId) &&
                          actorEffective.Roles.Any(role => role.ScopeType == "TENANT" && role.TenantId == requestedTenantId.ToString());
        var applicationActor = request.ScopeType == "APPLICATION" &&
                               (platformActor || actorEffective.Roles.Any(role => role.ScopeType == "APPLICATION" && role.ApplicationId == effectiveApplicationId));

        var scopeAuthorized = request.ScopeType == "PLATFORM" ? platformActor :
                              request.ScopeType == "TENANT" ? tenantActor :
                              request.ScopeType == "APPLICATION" ? applicationActor : false;
        if (!scopeAuthorized)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        if (request.ScopeType == "PLATFORM" && (request.TenantId is not null || request.ApplicationId is not null || request.SubscriptionId is not null) ||
            request.ScopeType == "TENANT" && (request.TenantId is null || request.ApplicationId is not null || request.SubscriptionId is not null) ||
            request.ScopeType == "APPLICATION" && (effectiveApplicationId is null || request.SubscriptionId is not null) ||
            request.ScopeType == "SUBSCRIPTION")
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        if (request.ScopeType == "TENANT")
        {
            if (!Guid.TryParse(request.TenantId, out var tenantId) ||
                !await db.TenantUsers.AnyAsync(value => value.TenantId == tenantId && value.UserId == userId && value.Status == "ACTIVE", cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return null;
            }
        }

        if (request.ScopeType == "APPLICATION" &&
            (!await db.UserApplicationAccess.AnyAsync(value => value.UserId == userId && value.ApplicationId == effectiveApplicationId && value.Status == "ACTIVE", cancellationToken)))
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var now = DateTime.UtcNow;
        var effectiveAt = request.EffectiveAt ?? now;
        var expiresAt = request.ExpiresAt;
        if (expiresAt.HasValue && expiresAt <= effectiveAt)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        Guid? tenantIdValue = Guid.TryParse(request.TenantId, out var parsedTenant) ? parsedTenant : null;
        var duplicate = await db.UserRoleAssignments.AnyAsync(value =>
            value.UserId == userId && value.RoleId == role.Id && value.ScopeType == request.ScopeType &&
            value.TenantId == tenantIdValue && value.SubscriptionId == request.SubscriptionId && value.ApplicationId == effectiveApplicationId &&
            value.Status == "ACTIVE" && value.RevokedAt == null,
            cancellationToken);
        if (duplicate)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var assignmentId = Guid.NewGuid();
        db.UserRoleAssignments.Add(new UserRoleAssignment
        {
            Id = assignmentId,
            UserId = userId,
            RoleId = role.Id,
            ScopeType = request.ScopeType,
            TenantId = tenantIdValue,
            SubscriptionId = request.SubscriptionId,
            ApplicationId = effectiveApplicationId,
            AssignedBy = actorId,
            EffectiveAt = effectiveAt,
            AssignedAt = now,
            ExpiresAt = expiresAt,
            RevokedBy = null,
            RevokedAt = null,
            Status = "ACTIVE",
            Reason = request.Reason,
            CreatedAt = now,
            UpdatedAt = now
        });

        target.AuthVersion += 1;
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(), UserId = userId, ActorUserId = actorId, ApplicationId = request.ApplicationId,
            EventType = "ROLE_ASSIGNED", Action = "ASSIGN", ResourceType = "USER_ROLE_ASSIGNMENT", ResourceId = assignmentId.ToString(),
            IpAddress = null, UserAgent = null, Metadata = null, CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new RoleAssignmentDto(assignmentId.ToString(), userId, role.Id, role.Code, request.ScopeType, tenantIdValue?.ToString(), request.SubscriptionId, effectiveApplicationId, effectiveAt, expiresAt, "ACTIVE");
    }

    public async Task<bool> RevokeRoleAsync(string actorId, string userId, Guid assignmentId, string? reason, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var actorEffective = await GetEffectivePermissionsAsync(actorId, cancellationToken);
        if (!actorEffective.Permissions.Contains("USER_ASSIGN_ROLE"))
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var assignment = await db.UserRoleAssignments.SingleOrDefaultAsync(value => value.Id == assignmentId && value.UserId == userId && value.Status == "ACTIVE", cancellationToken);
        var target = await db.Users.SingleOrDefaultAsync(value => value.Id == userId, cancellationToken);
        if (assignment is null || target is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var scopeAuthorized = assignment.ScopeType == "PLATFORM"
            ? actorEffective.Roles.Any(role => role.ScopeType == "PLATFORM")
            : assignment.ScopeType == "TENANT"
                ? actorEffective.Roles.Any(role => role.ScopeType == "TENANT" && role.TenantId == assignment.TenantId?.ToString())
                : assignment.ScopeType == "APPLICATION"
                    ? actorEffective.Roles.Any(role => role.ScopeType == "APPLICATION" && role.ApplicationId == assignment.ApplicationId)
                    : false;
        if (!scopeAuthorized)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var now = DateTime.UtcNow;
        assignment.Status = "REVOKED";
        assignment.RevokedAt = now;
        assignment.RevokedBy = actorId;
        assignment.Reason = reason;
        assignment.UpdatedAt = now;
        target.AuthVersion += 1;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(), UserId = userId, ActorUserId = actorId, ApplicationId = assignment.ApplicationId,
            EventType = "ROLE_REVOKED", Action = "REVOKE", ResourceType = "USER_ROLE_ASSIGNMENT", ResourceId = assignmentId.ToString(),
            IpAddress = null, UserAgent = null, Metadata = null, CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> AssignPermissionToRoleAsync(string actorId, string roleId, string permissionId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var actorEffective = await GetEffectivePermissionsAsync(actorId, cancellationToken);
        if (!actorEffective.Permissions.Contains("PERMISSION_MANAGE"))
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var role = await db.Roles.SingleOrDefaultAsync(value => value.Id == roleId && value.IsActive, cancellationToken);
        var permission = await db.Permissions.SingleOrDefaultAsync(value => value.Id == permissionId, cancellationToken);
        if (role is null || permission is null || permission.ApplicationId != role.ApplicationId)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        if (await db.RolePermissions.AnyAsync(value => value.RoleId == roleId && value.PermissionId == permissionId, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        db.RolePermissions.Add(new RolePermission { RoleId = roleId, PermissionId = permissionId });
        await BumpAffectedUsersAsync(roleId, cancellationToken);

        var now = DateTime.UtcNow;
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = null,
            ActorUserId = actorId,
            ApplicationId = role.ApplicationId,
            EventType = "ROLE_PERMISSION_ASSIGNED",
            Action = "ASSIGN_PERMISSION",
            ResourceType = "ROLE_PERMISSION",
            ResourceId = roleId + ":" + permissionId,
            IpAddress = null,
            UserAgent = null,
            Metadata = null,
            CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RevokePermissionFromRoleAsync(string actorId, string roleId, string permissionId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var actorEffective = await GetEffectivePermissionsAsync(actorId, cancellationToken);
        if (!actorEffective.Permissions.Contains("PERMISSION_MANAGE"))
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var link = await db.RolePermissions.SingleOrDefaultAsync(value => value.RoleId == roleId && value.PermissionId == permissionId, cancellationToken);
        var role = await db.Roles.SingleOrDefaultAsync(value => value.Id == roleId, cancellationToken);
        if (link is null || role is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        db.RolePermissions.Remove(link);
        await BumpAffectedUsersAsync(roleId, cancellationToken);

        var now = DateTime.UtcNow;
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = null,
            ActorUserId = actorId,
            ApplicationId = role.ApplicationId,
            EventType = "ROLE_PERMISSION_REVOKED",
            Action = "REVOKE_PERMISSION",
            ResourceType = "ROLE_PERMISSION",
            ResourceId = roleId + ":" + permissionId,
            IpAddress = null,
            UserAgent = null,
            Metadata = null,
            CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private async Task BumpAffectedUsersAsync(string roleId, CancellationToken cancellationToken)
    {
        var legacyUserIds = await db.UserRoles
            .AsNoTracking()
            .Where(value => value.RoleId == roleId)
            .Select(value => value.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var assignmentUserIds = await db.UserRoleAssignments
            .AsNoTracking()
            .Where(value => value.RoleId == roleId && value.Status == "ACTIVE" && value.RevokedAt == null)
            .Select(value => value.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        foreach (var userId in legacyUserIds.Concat(assignmentUserIds).Distinct())
        {
            var user = await db.Users.SingleOrDefaultAsync(value => value.Id == userId, cancellationToken);
            if (user is not null)
            {
                user.AuthVersion += 1;
                user.UpdatedAt = DateTime.UtcNow;
            }
        }
    }
}
