using NexaService.Application.Features.Auth.DTOs;

namespace NexaService.Application.Features.Auth.Interfaces;

public interface IRbacRepository
{
    Task<IReadOnlyCollection<RoleDto>> ListRolesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<RoleAssignmentDto>> ListAssignmentsAsync(string userId, CancellationToken cancellationToken = default);
    Task<EffectivePermissionsDto> GetEffectivePermissionsAsync(string userId, CancellationToken cancellationToken = default);
    Task<RoleAssignmentDto?> AssignRoleAsync(string actorId, string userId, AssignRoleRequest request, CancellationToken cancellationToken = default);
    Task<bool> RevokeRoleAsync(string actorId, string userId, Guid assignmentId, string? reason, CancellationToken cancellationToken = default);
    Task<bool> AssignPermissionToRoleAsync(string actorId, string roleId, string permissionId, CancellationToken cancellationToken = default);
    Task<bool> RevokePermissionFromRoleAsync(string actorId, string roleId, string permissionId, CancellationToken cancellationToken = default);
}
