namespace NexaService.Application.Features.Auth.DTOs;

public sealed record AuthProfileDto(
    string Id,
    string UserNumber,
    string Email,
    string? FirstName,
    string? LastName,
    string? DisplayName,
    string? ProfileImageUrl,
    string Status,
    DateTime? EmailVerified,
    DateTime? LastLoginAt,
    IReadOnlyCollection<ExternalIdentityDto> ExternalIdentities,
    IReadOnlyCollection<RoleAssignmentDto> Roles,
    IReadOnlyCollection<string> Permissions);

public sealed record ExternalIdentityDto(string Id, string Provider, string? ProviderEmail, string? ProviderDisplayName, DateTime? LastLoginAt);

public sealed record UpdateProfileRequest(string? FirstName, string? LastName, string? DisplayName, string? ProfileImageUrl);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record RequestEmailChangeRequest(string NewEmail);

public sealed record AdminUpdateUserStatusRequest(string Status);

public sealed record AdminCreateUserRequest(string Email, string FirstName, string LastName, string DisplayName, string? Password = null);

public sealed record AdminCreateUserResponse(string Id, string UserNumber, string Email, string Status, string InitialPassword);

public sealed record AdminEditUserRequest(string? FirstName, string? LastName, string? DisplayName, string? ProfileImageUrl);

public sealed record AdminResetPasswordResponse(string Password);

public sealed record UserSearchRequest(string? Query, string? Status, int Page, int PageSize, string? Sort, string? Direction);

public sealed record UserSearchResultDto(string Id, string UserNumber, string Email, string? DisplayName, string Status, DateTime? LastLoginAt, IReadOnlyCollection<string> Roles);

public sealed record PagedUserSearchResultDto(IReadOnlyCollection<UserSearchResultDto> Items, int Page, int PageSize, int TotalCount);
