using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class AuthTenantRepository : IAuthTenantRepository
{
    private static readonly string[] AdminTenantRoleCodes = ["TENANT_OWNER", "TENANT_ADMIN"];
    private readonly AuthDbContext db;

    public AuthTenantRepository(AuthDbContext db)
    {
        this.db = db;
    }

    public async Task<AuthIdentitySummary?> GetUserByIdAsync(string userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .Where(item => item.Id == userId)
            .Select(item => new { item.Id, item.Email, item.DisplayName, item.FirstName, item.LastName, item.Status })
            .SingleOrDefaultAsync(cancellationToken);

        return user is null
            ? null
            : new AuthIdentitySummary(user.Id, user.Email, ResolveDisplayName(user.DisplayName, user.FirstName, user.LastName, user.Email), user.Status);
    }

    public async Task<AuthIdentitySummary?> FindUserByEmailOrIdAsync(string emailOrUserId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(emailOrUserId))
            return null;

        var term = emailOrUserId.Trim();
        var lowered = term.ToLowerInvariant();
        var user = await db.Users.AsNoTracking()
            .Where(item => item.Id == term || item.Email.ToLower() == lowered)
            .Select(item => new { item.Id, item.Email, item.DisplayName, item.FirstName, item.LastName, item.Status })
            .FirstOrDefaultAsync(cancellationToken);

        return user is null
            ? null
            : new AuthIdentitySummary(user.Id, user.Email, ResolveDisplayName(user.DisplayName, user.FirstName, user.LastName, user.Email), user.Status);
    }

    public async Task<IReadOnlyDictionary<string, AuthIdentitySummary>> GetUsersByIdsAsync(
        IEnumerable<string> userIds,
        CancellationToken cancellationToken)
    {
        var distinct = userIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        if (distinct.Length == 0)
            return new Dictionary<string, AuthIdentitySummary>(StringComparer.Ordinal);

        var rows = await db.Users.AsNoTracking()
            .Where(item => distinct.Contains(item.Id))
            .Select(item => new { item.Id, item.Email, item.DisplayName, item.FirstName, item.LastName, item.Status })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(
            item => item.Id,
            item => new AuthIdentitySummary(item.Id, item.Email, ResolveDisplayName(item.DisplayName, item.FirstName, item.LastName, item.Email), item.Status),
            StringComparer.Ordinal);
    }

    public async Task<IReadOnlyCollection<OnboardingTenantDto>> ListTenantsAsync(
        string? ownerUserId,
        string? subscriberId,
        string? status,
        CancellationToken cancellationToken)
    {
        var query = db.Tenants.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(ownerUserId))
            query = query.Where(item => item.OwnerUserId == ownerUserId);
        if (!string.IsNullOrWhiteSpace(subscriberId))
            query = query.Where(item => item.SubscriberId == subscriberId);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(item => item.Status == status.Trim().ToUpperInvariant());

        var rows = await query.OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(ToDto).ToArray();
    }

    public async Task<IReadOnlyCollection<OnboardingTenantDto>> ListTenantsForUserAsync(string userId, CancellationToken cancellationToken)
    {
        var memberTenantIds = await db.TenantUsers.AsNoTracking()
            .Where(item => item.UserId == userId && item.Status != "REMOVED")
            .Select(item => item.TenantId)
            .ToListAsync(cancellationToken);

        var rows = await db.Tenants.AsNoTracking()
            .Where(item => item.OwnerUserId == userId || memberTenantIds.Contains(item.Id))
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return rows.Select(ToDto).ToArray();
    }

    public async Task<OnboardingTenantDto?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var row = await db.Tenants.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == tenantId, cancellationToken);
        return row is null ? null : ToDto(row);
    }

    public async Task<OnboardingOperationResult<OnboardingTenantDto>> CreateTenantAsync(
        CreateAuthTenantRecord request,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var loweredName = request.Name.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(request.SubscriberId))
            {
                var duplicateName = await db.Tenants.AsNoTracking()
                    .AnyAsync(item => item.SubscriberId == request.SubscriberId &&
                                      item.Name.ToLower() == loweredName &&
                                      item.Status != "CLOSED", cancellationToken);
                if (duplicateName)
                {
                    if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                    return new(null, "DUPLICATE_TENANT", "A tenant with this name already exists for the subscriber.");
                }
            }

            var codeExists = await db.Tenants.AsNoTracking()
                .AnyAsync(item => item.Code == request.Code, cancellationToken);
            if (codeExists)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "DUPLICATE_TENANT_CODE", "Tenant code already exists.");
            }

            var now = DateTime.UtcNow;
            var tenantStatus = string.IsNullOrWhiteSpace(request.Status) ? "PENDING" : request.Status.Trim().ToUpperInvariant();
            var tenant = new Tenant
            {
                Id = Guid.NewGuid(),
                Code = request.Code.Trim().ToUpperInvariant(),
                Name = request.Name.Trim(),
                Status = tenantStatus,
                SubscriberId = request.SubscriberId,
                OwnerUserId = request.OwnerUserId,
                CreatedAt = now,
                UpdatedAt = now
            };

            db.Tenants.Add(tenant);
            db.TenantUsers.Add(new TenantUser
            {
                Id = Guid.NewGuid(),
                TenantId = tenant.Id,
                UserId = request.OwnerUserId,
                Status = tenantStatus == "ACTIVE" ? "ACTIVE" : "PENDING",
                JoinedAt = now,
                CreatedAt = now,
                UpdatedAt = now
            });

            if (tenantStatus == "ACTIVE")
                await EnsureTenantRoleAssignmentAsync(tenant.Id, request.OwnerUserId, "TENANT_OWNER", request.OwnerUserId, now, cancellationToken);

            AddAuthAudit(request.OwnerUserId, "TENANT_REGISTERED", tenant.Id.ToString(), new { tenant.Code, tenant.Name, tenant.Status, tenant.SubscriberId }, now);
            await db.SaveChangesAsync(cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            return new(ToDto(tenant), null);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            return new(null, "DUPLICATE_TENANT_CODE", "Tenant code already exists.");
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<OnboardingOperationResult<OnboardingTenantDto>> UpdateTenantApprovalStatusAsync(
        Guid tenantId,
        string targetStatus,
        string actorId,
        string? reviewNotes,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var tenant = await db.Tenants.SingleOrDefaultAsync(item => item.Id == tenantId, cancellationToken);
            if (tenant is null)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "TENANT_NOT_FOUND", "Tenant not found.");
            }

            if (!string.Equals(tenant.Status, "PENDING", StringComparison.OrdinalIgnoreCase))
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "ALREADY_PROCESSED", "Tenant registration has already been processed.");
            }

            var now = DateTime.UtcNow;
            var normalized = targetStatus.Trim().ToUpperInvariant();
            tenant.Status = normalized;
            tenant.ReviewedBy = actorId;
            tenant.ReviewedAt = now;
            tenant.ReviewNotes = string.IsNullOrWhiteSpace(reviewNotes) ? null : reviewNotes.Trim();
            tenant.UpdatedAt = now;

            if (!string.IsNullOrWhiteSpace(tenant.OwnerUserId))
            {
                var ownerMembership = await db.TenantUsers
                    .SingleOrDefaultAsync(item => item.TenantId == tenant.Id && item.UserId == tenant.OwnerUserId, cancellationToken);

                if (normalized == "ACTIVE")
                {
                    if (ownerMembership is null)
                    {
                        db.TenantUsers.Add(new TenantUser
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenant.Id,
                            UserId = tenant.OwnerUserId,
                            Status = "ACTIVE",
                            JoinedAt = now,
                            CreatedAt = now,
                            UpdatedAt = now
                        });
                    }
                    else
                    {
                        ownerMembership.Status = "ACTIVE";
                        ownerMembership.RemovedAt = null;
                        ownerMembership.UpdatedAt = now;
                    }

                    await EnsureTenantRoleAssignmentAsync(tenant.Id, tenant.OwnerUserId, "TENANT_OWNER", actorId, now, cancellationToken);
                }
                else if (ownerMembership is not null)
                {
                    ownerMembership.Status = "REMOVED";
                    ownerMembership.RemovedAt = now;
                    ownerMembership.UpdatedAt = now;
                }
            }

            AddAuthAudit(actorId, normalized == "ACTIVE" ? "TENANT_APPROVED" : "TENANT_REJECTED", tenant.Id.ToString(), new { tenant.Status, reviewNotes }, now);
            await db.SaveChangesAsync(cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            return new(ToDto(tenant), null);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> IsTenantAdminAsync(Guid tenantId, string userId, CancellationToken cancellationToken)
    {
        var isOwner = await db.Tenants.AsNoTracking()
            .AnyAsync(item => item.Id == tenantId && item.OwnerUserId == userId && item.Status == "ACTIVE", cancellationToken);
        if (isOwner)
            return true;

        var isActiveMember = await db.TenantUsers.AsNoTracking()
            .AnyAsync(item => item.TenantId == tenantId && item.UserId == userId && item.Status == "ACTIVE", cancellationToken);
        if (!isActiveMember)
            return false;

        var now = DateTime.UtcNow;
        return await db.UserRoleAssignments.AsNoTracking()
            .Join(db.Roles.AsNoTracking(), assignment => assignment.RoleId, role => role.Id, (assignment, role) => new { assignment, role })
            .AnyAsync(item =>
                item.assignment.UserId == userId &&
                item.assignment.TenantId == tenantId &&
                item.assignment.Status == "ACTIVE" &&
                (item.assignment.ExpiresAt == null || item.assignment.ExpiresAt > now) &&
                item.role.IsActive &&
                AdminTenantRoleCodes.Contains(item.role.Code), cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> GetActiveAdminTenantIdsAsync(string userId, CancellationToken cancellationToken)
    {
        var owned = await db.Tenants.AsNoTracking()
            .Where(item => item.OwnerUserId == userId && item.Status == "ACTIVE")
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var assigned = await db.UserRoleAssignments.AsNoTracking()
            .Join(db.Roles.AsNoTracking(), assignment => assignment.RoleId, role => role.Id, (assignment, role) => new { assignment, role })
            .Where(item =>
                item.assignment.UserId == userId &&
                item.assignment.TenantId != null &&
                item.assignment.Status == "ACTIVE" &&
                (item.assignment.ExpiresAt == null || item.assignment.ExpiresAt > now) &&
                item.role.IsActive &&
                AdminTenantRoleCodes.Contains(item.role.Code))
            .Select(item => item.assignment.TenantId!.Value)
            .ToListAsync(cancellationToken);

        return owned.Concat(assigned).Distinct().ToArray();
    }

    public Task<bool> IsActiveTenantMemberAsync(Guid tenantId, string userId, CancellationToken cancellationToken)
        => db.TenantUsers.AsNoTracking()
            .AnyAsync(item => item.TenantId == tenantId && item.UserId == userId && item.Status == "ACTIVE", cancellationToken);

    public async Task<IReadOnlyCollection<TenantMemberDto>> ListTenantMembersAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var memberships = await db.TenantUsers.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.Status != "REMOVED")
            .OrderBy(item => item.JoinedAt)
            .ToListAsync(cancellationToken);

        if (memberships.Count == 0)
            return Array.Empty<TenantMemberDto>();

        var userIds = memberships.Select(item => item.UserId).Distinct(StringComparer.Ordinal).ToArray();
        var users = await GetUsersByIdsAsync(userIds, cancellationToken);
        var roleRows = await db.UserRoleAssignments.AsNoTracking()
            .Join(db.Roles.AsNoTracking(), assignment => assignment.RoleId, role => role.Id, (assignment, role) => new { assignment, role })
            .Where(item => item.assignment.TenantId == tenantId && item.assignment.Status == "ACTIVE" && userIds.Contains(item.assignment.UserId))
            .Select(item => new { item.assignment.UserId, item.role.Code })
            .ToListAsync(cancellationToken);

        var rolesByUser = roleRows
            .GroupBy(item => item.UserId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => (IReadOnlyCollection<string>)group.Select(item => item.Code).Distinct().ToArray(), StringComparer.Ordinal);

        return memberships.Select(member =>
        {
            users.TryGetValue(member.UserId, out var user);
            rolesByUser.TryGetValue(member.UserId, out var roles);
            return new TenantMemberDto(
                member.Id,
                member.TenantId,
                member.UserId,
                user?.Email ?? string.Empty,
                user?.DisplayName ?? member.UserId,
                member.Status,
                roles ?? Array.Empty<string>(),
                Array.Empty<string>(),
                member.JoinedAt);
        }).ToArray();
    }

    public async Task<OnboardingOperationResult<TenantMemberDto>> InviteMemberAsync(
        Guid tenantId,
        string targetUserId,
        string? roleCode,
        string actorId,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var existing = await db.TenantUsers
                .SingleOrDefaultAsync(item => item.TenantId == tenantId && item.UserId == targetUserId, cancellationToken);
            if (existing is not null && existing.Status is "ACTIVE" or "PENDING")
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "MEMBER_ALREADY_EXISTS", "User already has a membership or pending invitation in this tenant.");
            }

            var now = DateTime.UtcNow;
            if (existing is null)
            {
                existing = new TenantUser
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    UserId = targetUserId,
                    Status = "PENDING",
                    JoinedAt = now,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                db.TenantUsers.Add(existing);
            }
            else
            {
                existing.Status = "PENDING";
                existing.RemovedAt = null;
                existing.UpdatedAt = now;
            }

            var requestedRole = string.IsNullOrWhiteSpace(roleCode) ? "TENANT_MEMBER" : roleCode.Trim().ToUpperInvariant();
            AddAuthAudit(actorId, "TENANT_USER_INVITED", existing.Id.ToString(), new { tenantId, targetUserId, requestedRole }, now);
            await db.SaveChangesAsync(cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            var user = await GetUserByIdAsync(targetUserId, cancellationToken);
            return new(new TenantMemberDto(
                existing.Id,
                tenantId,
                targetUserId,
                user?.Email ?? string.Empty,
                user?.DisplayName ?? targetUserId,
                existing.Status,
                Array.Empty<string>(),
                Array.Empty<string>(),
                existing.JoinedAt), null);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<OnboardingOperationResult<TenantMemberDto>> ApproveMemberAsync(
        Guid tenantId,
        string targetUserId,
        string? roleCode,
        string actorId,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var membership = await db.TenantUsers
                .SingleOrDefaultAsync(item => item.TenantId == tenantId && item.UserId == targetUserId, cancellationToken);
            if (membership is null)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "MEMBER_NOT_FOUND", "Tenant membership invitation not found.");
            }

            var now = DateTime.UtcNow;
            membership.Status = "ACTIVE";
            membership.RemovedAt = null;
            membership.UpdatedAt = now;

            var effectiveRole = string.IsNullOrWhiteSpace(roleCode) ? "TENANT_MEMBER" : roleCode.Trim().ToUpperInvariant();
            await EnsureTenantRoleAssignmentAsync(tenantId, targetUserId, effectiveRole, actorId, now, cancellationToken);

            AddAuthAudit(actorId, "TENANT_USER_APPROVED", membership.Id.ToString(), new { tenantId, targetUserId, effectiveRole }, now);
            await db.SaveChangesAsync(cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            var members = await ListTenantMembersAsync(tenantId, cancellationToken);
            var updated = members.First(item => item.UserId == targetUserId);
            return new(updated, null);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task EnsureTenantRoleAssignmentAsync(
        Guid tenantId,
        string userId,
        string roleCode,
        string assignedBy,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var role = await db.Roles.AsNoTracking()
            .Where(item => item.IsActive && item.Scope == "TENANT" && item.Code == roleCode)
            .FirstOrDefaultAsync(cancellationToken);
        if (role is null)
            return;

        var alreadyAssigned = await db.UserRoleAssignments.AsNoTracking()
            .AnyAsync(item => item.UserId == userId && item.RoleId == role.Id && item.TenantId == tenantId && item.Status == "ACTIVE", cancellationToken);
        if (alreadyAssigned)
            return;

        db.UserRoleAssignments.Add(new UserRoleAssignment
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = role.Id,
            ScopeType = "TENANT",
            TenantId = tenantId,
            AssignedBy = assignedBy,
            EffectiveAt = now,
            AssignedAt = now,
            Status = "ACTIVE",
            Reason = "Assigned via tenant onboarding workflow.",
            CreatedAt = now,
            UpdatedAt = now
        });
    }

    private void AddAuthAudit(string actorId, string action, string resourceId, object metadata, DateTime now)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            ActorUserId = actorId,
            EventType = "TENANT_MANAGEMENT",
            Action = action,
            ResourceType = "TENANT",
            ResourceId = resourceId,
            Metadata = JsonSerializer.Serialize(metadata),
            CreatedAt = now
        });
    }

    private static string ResolveDisplayName(string? displayName, string? firstName, string? lastName, string email)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
            return displayName.Trim();
        var combined = $"{firstName} {lastName}".Trim();
        return string.IsNullOrWhiteSpace(combined) ? email : combined;
    }

    private static OnboardingTenantDto ToDto(Tenant row) => new(
        row.Id,
        row.SubscriberId,
        row.OwnerUserId,
        null,
        null,
        row.Code,
        row.Name,
        row.Status,
        row.ReviewedBy,
        row.ReviewedAt,
        row.ReviewNotes,
        row.CreatedAt,
        row.UpdatedAt);
}
