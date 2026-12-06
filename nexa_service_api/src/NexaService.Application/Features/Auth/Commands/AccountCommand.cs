using System.Security.Cryptography;
using System.Text;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Application.Features.Auth.Commands;

public sealed class AccountCommand
{
    private readonly IAccountRepository repository;
    private readonly IPasswordHasher passwordHasher;
    private readonly IPasswordVerifier passwordVerifier;

    public AccountCommand(IAccountRepository repository, IPasswordHasher passwordHasher, IPasswordVerifier passwordVerifier)
    {
        this.repository = repository;
        this.passwordHasher = passwordHasher;
        this.passwordVerifier = passwordVerifier;
    }

    public Task<AuthProfileDto?> GetProfileAsync(string userId, CancellationToken cancellationToken = default)
        => repository.GetProfileAsync(userId, cancellationToken);

    public async Task<bool> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        if ((request.FirstName?.Length ?? 0) > 100 ||
            (request.LastName?.Length ?? 0) > 100 ||
            (request.DisplayName?.Length ?? 0) > 200 ||
            (request.ProfileImageUrl?.Length ?? 0) > 2048)
        {
            return false;
        }

        return await repository.UpdateProfileAsync(userId, new UpdateProfileRequest(
            request.FirstName?.Trim(),
            request.LastName?.Trim(),
            request.DisplayName?.Trim(),
            request.ProfileImageUrl?.Trim()), cancellationToken);
    }

    public async Task<bool> ChangePasswordAsync(string userId, ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.CurrentPassword) || request.NewPassword.Length < 8)
        {
            return false;
        }

        var currentHash = await repository.GetPasswordHashAsync(userId, cancellationToken);
        if (string.IsNullOrWhiteSpace(currentHash) || !passwordVerifier.Verify(request.CurrentPassword, currentHash))
        {
            return false;
        }

        var newHash = passwordHasher.HashPassword(request.NewPassword, 12);
        return await repository.ChangePasswordAsync(userId, currentHash, newHash, cancellationToken);
    }

    public async Task<(bool Success, string? RawToken)> RequestEmailChangeAsync(string userId, string newEmail, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = newEmail?.Trim().ToLowerInvariant() ?? string.Empty;
        if (normalizedEmail.Length == 0 || normalizedEmail.Length > 320)
        {
            return (false, null);
        }

        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))).ToLowerInvariant();
        var success = await repository.RequestEmailChangeAsync(userId, normalizedEmail, tokenHash, DateTime.UtcNow.AddMinutes(15), cancellationToken);
        return success ? (true, rawToken) : (false, null);
    }

    public Task<PagedUserSearchResultDto> SearchUsersAsync(UserSearchRequest request, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        return repository.SearchUsersAsync(request with { Page = page, PageSize = pageSize }, cancellationToken);
    }

    public async Task<AdminCreateUserResponse?> CreateUserAsync(string actorId, AdminCreateUserRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        var firstName = request.FirstName?.Trim() ?? string.Empty;
        var lastName = request.LastName?.Trim() ?? string.Empty;
        var displayName = request.DisplayName?.Trim() ?? string.Empty;
        if (email.Length == 0 || email.Length > 320 || firstName.Length == 0 || lastName.Length == 0 || displayName.Length == 0)
        {
            return null;
        }

        var initialPassword = !string.IsNullOrWhiteSpace(request.Password)
            ? request.Password
            : GenerateInitialPassword();
        if (initialPassword.Length < 8)
        {
            return null;
        }

        var passwordHash = passwordHasher.HashPassword(initialPassword, 10);
        return await repository.CreateUserAsync(actorId, new AdminCreateUserRequest(email, firstName, lastName, displayName, initialPassword), passwordHash, initialPassword, cancellationToken);
    }

    public Task<bool> EditUserAsync(string actorId, string userId, AdminEditUserRequest request, CancellationToken cancellationToken = default)
        => repository.EditUserAsync(actorId, userId, request, cancellationToken);

    public async Task<AdminResetPasswordResponse?> AdminResetPasswordAsync(string actorId, string userId, CancellationToken cancellationToken = default)
    {
        var password = GenerateInitialPassword();
        var passwordHash = passwordHasher.HashPassword(password, 12);
        var changed = await repository.AdminResetPasswordAsync(actorId, userId, passwordHash, cancellationToken);
        return changed ? new AdminResetPasswordResponse(password) : null;
    }

    private static string GenerateInitialPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "@#$%";
        const string all = upper + lower + digits + symbols;

        var chars = new char[16];
        chars[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        chars[3] = symbols[RandomNumberGenerator.GetInt32(symbols.Length)];
        for (var i = 4; i < chars.Length; i++)
        {
            chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        }

        for (var i = chars.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
    }

    public Task<bool> SetUserStatusAsync(string actorId, string userId, string status, CancellationToken cancellationToken = default)
    {
        if (status is not ("PENDING" or "ACTIVE" or "SUSPENDED" or "LOCKED" or "DISABLED"))
        {
            return Task.FromResult(false);
        }
        return repository.SetUserStatusAsync(actorId, userId, status, cancellationToken);
    }
}
