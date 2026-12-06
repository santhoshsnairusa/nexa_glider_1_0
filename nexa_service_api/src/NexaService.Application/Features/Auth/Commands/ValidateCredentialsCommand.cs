using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Application.Features.Auth.Commands;

public sealed class ValidateCredentialsCommand
{
    private readonly ILoginRepository repository;
    private readonly IPasswordVerifier passwordVerifier;
    private readonly ITokenService? tokenService;

    public ValidateCredentialsCommand(ILoginRepository repository, IPasswordVerifier passwordVerifier, ITokenService? tokenService = null)
    {
        this.repository = repository;
        this.passwordVerifier = passwordVerifier;
        this.tokenService = tokenService;
    }

    public async Task<LoginResult> ExecuteAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        var password = request.Password ?? string.Empty;

        if (email.Length == 0 || password.Length == 0)
        {
            await repository.RecordLoginAuditAsync(null, "LOGIN_FAILED", DateTime.UtcNow, cancellationToken);
            return LoginResult.InvalidCredentials();
        }

        var user = await repository.FindByEmailAsync(email, cancellationToken);
        var valid = user is not null &&
                    !string.IsNullOrEmpty(user.PasswordHash) &&
                    user.Status == "ACTIVE" &&
                    passwordVerifier.Verify(password, user.PasswordHash);

        if (user is not null && user.Status != "ACTIVE")
        {
            await repository.RecordLoginAuditAsync(user.Id, "LOGIN_FAILED_INACTIVE_ACCOUNT", DateTime.UtcNow, cancellationToken);
            return LoginResult.InactiveAccount();
        }

        if (!valid || user is null)
        {
            await repository.RecordLoginAuditAsync(user?.Id, "LOGIN_FAILED", DateTime.UtcNow, cancellationToken);
            return LoginResult.InvalidCredentials();
        }

        var lastLoginAt = DateTime.UtcNow;
        await repository.UpdateLastLoginAsync(user.Id, lastLoginAt, cancellationToken);
        await repository.RecordLoginAuditAsync(user.Id, "LOGIN_SUCCESS", lastLoginAt, cancellationToken);

        IssuedTokens? issued = null;
        if (!string.IsNullOrWhiteSpace(request.ApplicationCode) && tokenService is not null)
        {
            issued = await tokenService.IssueAsync(user.Id, request.ApplicationCode, cancellationToken);
            if (issued is null)
            {
                return LoginResult.InvalidCredentials();
            }
        }

        return LoginResult.Success(new LoginResponse(
            user.Id,
            user.UserNumber,
            user.Email,
            user.DisplayName,
            user.Status,
            user.AuthVersion,
            issued?.AccessToken,
            issued?.RefreshTokenId,
            issued?.RefreshToken));
    }

    public async Task<EmailLookupResult> LookupEmailAsync(
        string? rawEmail,
        IReadOnlyCollection<string> configuredProviders,
        CancellationToken cancellationToken = default)
    {
        var email = rawEmail?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@') || email.Length > 254)
        {
            return new EmailLookupResult(
                Found: false,
                HasPassword: false,
                Providers: Array.Empty<string>(),
                Message: "Please enter a valid email address.",
                InvalidFormat: true);
        }

        var record = await repository.LookupEmailAuthMethodsAsync(email, cancellationToken);
        if (record is null)
        {
            return new EmailLookupResult(
                Found: false,
                HasPassword: false,
                Providers: Array.Empty<string>(),
                Message: "Email not found. Check your email or continue as a new customer.",
                InvalidFormat: false);
        }

        var configuredSet = new HashSet<string>(configuredProviders, StringComparer.OrdinalIgnoreCase);
        var supportedProviders = record.LinkedProviders
            .Where(p => configuredSet.Contains(p))
            .Union(configuredSet, StringComparer.OrdinalIgnoreCase)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new EmailLookupResult(
            Found: true,
            HasPassword: record.HasPassword,
            Providers: supportedProviders,
            Message: null,
            InvalidFormat: false);
    }
}

public sealed record EmailLookupRequest(string Email);

public sealed record EmailLookupResult(
    bool Found,
    bool HasPassword,
    IReadOnlyCollection<string> Providers,
    string? Message,
    bool InvalidFormat);

public sealed record LoginResult
{
    public LoginResponse? User { get; init; }
    public string? ErrorCode { get; init; }

    public static LoginResult Success(LoginResponse user) => new() { User = user };
    public static LoginResult InvalidCredentials() => new() { ErrorCode = "INVALID_CREDENTIALS" };
    public static LoginResult InactiveAccount() => new() { ErrorCode = "INACTIVE_ACCOUNT" };
}
