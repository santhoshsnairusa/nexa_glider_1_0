using NexaService.Application.Features.Auth.DTOs;

namespace NexaService.Application.Features.Auth.Interfaces;

public interface IAccountRepository
{
    Task<AuthProfileDto?> GetProfileAsync(string userId, CancellationToken cancellationToken = default);
    Task<bool> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken cancellationToken = default);
    Task<bool> ChangePasswordAsync(string userId, string currentPasswordHash, string newPasswordHash, CancellationToken cancellationToken = default);
    Task<bool> RequestEmailChangeAsync(string userId, string newEmail, string verificationTokenHash, DateTime expiresAt, CancellationToken cancellationToken = default);
    Task<PagedUserSearchResultDto> SearchUsersAsync(UserSearchRequest request, CancellationToken cancellationToken = default);
    Task<bool> SetUserStatusAsync(string actorId, string userId, string status, CancellationToken cancellationToken = default);
    Task<string?> GetPasswordHashAsync(string userId, CancellationToken cancellationToken = default);
    Task<AdminCreateUserResponse?> CreateUserAsync(string actorId, AdminCreateUserRequest request, string passwordHash, string initialPassword, CancellationToken cancellationToken = default);
    Task<bool> EditUserAsync(string actorId, string userId, AdminEditUserRequest request, CancellationToken cancellationToken = default);
    Task<bool> AdminResetPasswordAsync(string actorId, string userId, string passwordHash, CancellationToken cancellationToken = default);
}
