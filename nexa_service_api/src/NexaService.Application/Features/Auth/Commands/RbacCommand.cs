using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Application.Features.Auth.Commands;

public sealed class RbacCommand
{
    private readonly IRbacRepository repository;

    public RbacCommand(IRbacRepository repository)
    {
        this.repository = repository;
    }

    public Task<IReadOnlyCollection<RoleDto>> ListRolesAsync(CancellationToken cancellationToken = default)
        => repository.ListRolesAsync(cancellationToken);

    public Task<IReadOnlyCollection<RoleAssignmentDto>> ListAssignmentsAsync(string userId, CancellationToken cancellationToken = default)
        => repository.ListAssignmentsAsync(userId, cancellationToken);

    public Task<EffectivePermissionsDto> GetEffectivePermissionsAsync(string userId, CancellationToken cancellationToken = default)
        => repository.GetEffectivePermissionsAsync(userId, cancellationToken);

    public async Task<RoleAssignmentDto?> AssignRoleAsync(string actorId, string userId, AssignRoleRequest request, CancellationToken cancellationToken = default)
    {
        if (request.ScopeType == "SUBSCRIPTION")
        {
            return null;
        }

        if (request.EffectiveAt.HasValue && request.ExpiresAt.HasValue && request.ExpiresAt <= request.EffectiveAt)
        {
            return null;
        }

        return await repository.AssignRoleAsync(actorId, userId, request, cancellationToken);
    }

    public Task<bool> RevokeRoleAsync(string actorId, string userId, Guid assignmentId, string? reason, CancellationToken cancellationToken = default)
        => repository.RevokeRoleAsync(actorId, userId, assignmentId, reason, cancellationToken);

    public Task<bool> AssignPermissionToRoleAsync(string actorId, string roleId, string permissionId, CancellationToken cancellationToken = default)
        => repository.AssignPermissionToRoleAsync(actorId, roleId, permissionId, cancellationToken);

    public Task<bool> RevokePermissionFromRoleAsync(string actorId, string roleId, string permissionId, CancellationToken cancellationToken = default)
        => repository.RevokePermissionFromRoleAsync(actorId, roleId, permissionId, cancellationToken);
}
