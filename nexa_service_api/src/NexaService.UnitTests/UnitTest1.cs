using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using NexaService.Domain.Auth.Entities;
using NexaService.Domain.Auth.Enums;
using NexaService.Infrastructure;
using NexaService.Application.Features.Auth.Commands;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.UnitTests;

public class DatabaseOptionsTests
{
    [Fact]
    public void Prisma_connection_url_is_converted_to_npgsql_with_auth_schema()
    {
        var configuration = new ConfigurationManager();
        configuration["Database:Auth:ConnectionString"] = "postgresql://localhost:5433/nexaware?schema=nexa_auth";

        var connection = DependencyInjection.ResolveConnectionString(configuration, "Database:Auth:ConnectionString", "NEXA_AUTH_DATABASE_URL", "nexa_auth");

        Assert.Contains("Host=localhost", connection);
        Assert.Contains("Port=5433", connection);
        Assert.Contains("Database=nexaware", connection);
        Assert.Contains("Search Path=nexa_auth", connection);
    }

    [Fact]
    public void Auth_domain_identity_inventory_is_representable()
    {
        var account = new AuthAccount
        {
            Id = "identity-id",
            UserNumber = "NEX-TEST",
            Email = "identity@example.test",
            Status = AuthUserStatus.Active.ToString().ToUpperInvariant(),
            AuthVersion = 1
        };
        var externalIdentity = new ExternalIdentityLink
        {
            Id = "external-id",
            UserId = account.Id,
            Provider = ExternalIdentityProvider.Google.ToString(),
            ProviderSubject = "provider-subject"
        };

        Assert.Equal(account.Id, externalIdentity.UserId);
        Assert.Equal("ACTIVE", account.Status);
    }

    [Fact]
    public async Task Registration_normalizes_email_and_returns_success()
    {
        var repository = new FakeRegistrationRepository();
        var command = new RegisterUserCommand(repository, new FakePasswordHasher());

        var result = await command.ExecuteAsync(new RegisterUserRequest("  Alex  ", "  Morgan ", " Alex Morgan ", "  Alex.Morgan@Example.Test  ", "StrongPassword123!"));

        Assert.Null(result.ErrorCode);
        Assert.NotNull(result.User);
        Assert.Equal("alex.morgan@example.test", repository.RegisteredEmail);
        Assert.Equal("Alex", repository.RegisteredRequest?.FirstName);
        Assert.StartsWith("NEX-", repository.RegisteredUserNumber);
    }

    [Fact]
    public async Task Login_normalizes_email_and_preserves_auth_version()
    {
        var repository = new LoginRepositoryFake(status: "ACTIVE", passwordHash: "$2b$10$test", passwordValid: true);
        var command = new ValidateCredentialsCommand(repository, new PasswordVerifierFake(true));

        var result = await command.ExecuteAsync(new LoginRequest("  Alex.Morgan@Example.Test  ", "StrongPassword123!"));

        Assert.Null(result.ErrorCode);
        Assert.NotNull(result.User);
        Assert.Equal("alex.morgan@example.test", repository.RequestedEmail);
        Assert.Equal(3, result.User.AuthVersion);
        Assert.True(repository.LastLoginUpdated);
    }

    [Fact]
    public async Task Login_returns_generic_failure_for_wrong_password()
    {
        var repository = new LoginRepositoryFake(status: "ACTIVE", passwordHash: "$2b$10$test", passwordValid: false);
        var command = new ValidateCredentialsCommand(repository, new PasswordVerifierFake(false));

        var result = await command.ExecuteAsync(new LoginRequest("alex@example.test", "wrong-password"));

        Assert.Equal("INVALID_CREDENTIALS", result.ErrorCode);
        Assert.False(repository.LastLoginUpdated);
    }

    [Fact]
    public async Task Login_rejects_locked_account_with_generic_failure()
    {
        var repository = new LoginRepositoryFake(status: "LOCKED", passwordHash: "$2b$10$test", passwordValid: true);
        var command = new ValidateCredentialsCommand(repository, new PasswordVerifierFake(true));

        var result = await command.ExecuteAsync(new LoginRequest("alex@example.test", "StrongPassword123!"));

        Assert.Equal("INVALID_CREDENTIALS", result.ErrorCode);
        Assert.False(repository.LastLoginUpdated);
    }

    [Fact]
    public async Task Registration_rejects_short_password()
    {
        var repository = new FakeRegistrationRepository();
        var command = new RegisterUserCommand(repository, new FakePasswordHasher());

        var result = await command.ExecuteAsync(new RegisterUserRequest("Alex", "Morgan", "Alex Morgan", "alex@example.test", "short"));

        Assert.Equal("INVALID_INPUT", result.ErrorCode);
        Assert.False(repository.RegisterCalled);
    }

    [Fact]
    public async Task Registration_returns_email_taken_for_duplicate()
    {
        var repository = new FakeRegistrationRepository { EmailExists = true };
        var command = new RegisterUserCommand(repository, new FakePasswordHasher());

        var result = await command.ExecuteAsync(new RegisterUserRequest("Alex", "Morgan", "Alex Morgan", "alex@example.test", "StrongPassword123!"));

        Assert.Equal("EMAIL_TAKEN", result.ErrorCode);
    }

    [Fact]
    public void Hs256_access_token_requires_matching_signature_issuer_and_audience()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("test-signing-key-at-least-32-characters"));
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, "user-id")]),
            Issuer = "nexaware-identity",
            Audience = "nexaware-apps",
            NotBefore = DateTime.UtcNow,
            Expires = DateTime.UtcNow.AddMinutes(60),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };

        var encoded = new JwtSecurityTokenHandler().CreateEncodedJwt(descriptor);
        var parameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = key,
            ValidateIssuer = true,
            ValidIssuer = "nexaware-identity",
            ValidateAudience = true,
            ValidAudience = "nexaware-apps",
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(encoded, parameters, out _);
        Assert.Equal("user-id", principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value);

        parameters.ValidAudience = "different-audience";
        Assert.Throws<SecurityTokenInvalidAudienceException>(() =>
            new JwtSecurityTokenHandler().ValidateToken(encoded, parameters, out _));
    }

    [Fact]
    public async Task External_login_rejects_unknown_provider()
    {
        var repository = new ExternalIdentityRepositoryFake(false);
        var command = new ExternalLoginCommand(repository, new TokenServiceFake());

        var result = await command.ExecuteAsync(new ExternalLoginRequest("unknown", "subject", "alex@example.test", null, null, null, null, null));

        Assert.Equal("INVALID_EXTERNAL_IDENTITY", result.ErrorCode);
        Assert.False(repository.Called);
    }

    [Fact]
    public async Task External_login_requires_provider_subject_and_email()
    {
        var repository = new ExternalIdentityRepositoryFake(false);
        var command = new ExternalLoginCommand(repository, new TokenServiceFake());

        var result = await command.ExecuteAsync(new ExternalLoginRequest("google", "", "alex@example.test", null, null, null, null, null));

        Assert.Equal("INVALID_EXTERNAL_IDENTITY", result.ErrorCode);
        Assert.False(repository.Called);

        var missingEmail = await command.ExecuteAsync(new ExternalLoginRequest("google", "subject", null, null, null, null, null, null));
        Assert.Equal("EMAIL_REQUIRED", missingEmail.ErrorCode);
    }

    [Fact]
    public async Task External_login_does_not_auto_link_matching_email()
    {
        var repository = new ExternalIdentityRepositoryFake(true);
        var command = new ExternalLoginCommand(repository, new TokenServiceFake());

        var result = await command.ExecuteAsync(new ExternalLoginRequest("google", "provider-subject", "Alex@Example.Test", "Alex", null, null, null, null));

        Assert.Equal("EMAIL_TAKEN_OR_NOT_LINKABLE", result.ErrorCode);
        Assert.True(repository.Called);
        Assert.Equal("alex@example.test", repository.Request?.Email);
    }

    [Fact]
    public async Task Forgot_password_prevents_account_enumeration()
    {
        var repository = new VerificationRepositoryFake(userExists: false);
        var email = new EmailSenderFake();
        var command = new VerificationRecoveryCommand(repository, email, new FakePasswordHasher());

        var result = await command.ForgotPasswordAsync("missing@example.test", "https://auth.example.test");

        Assert.True(result.IsSuccess);
        Assert.False(email.Sent);
    }

    [Fact]
    public async Task Password_reset_uses_sha256_hash_and_bcrypt_cost12()
    {
        var repository = new VerificationRepositoryFake(userExists: true);
        var email = new EmailSenderFake();
        var passwordHasher = new FakePasswordHasher();
        var command = new VerificationRecoveryCommand(repository, email, passwordHasher);

        var result = await command.ResetPasswordAsync("alex@example.test", "0123456789abcdef0123456789abcdef", "StrongPassword123!");

        Assert.True(result.IsSuccess);
        Assert.Equal(12, passwordHasher.LastWorkFactor);
        Assert.Equal(64, repository.LastTokenHash?.Length);
    }

    [Fact]
    public async Task Password_reset_rejects_short_password()
    {
        var repository = new VerificationRepositoryFake(userExists: true);
        var command = new VerificationRecoveryCommand(repository, new EmailSenderFake(), new FakePasswordHasher());

        var result = await command.ResetPasswordAsync("alex@example.test", "valid-token", "short");

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task Rbac_rejects_subscription_scope_until_subscription_support_exists()
    {
        var repository = new RbacRepositoryFake();
        var command = new RbacCommand(repository);

        var result = await command.AssignRoleAsync(
            "actor-id",
            "user-id",
            new AssignRoleRequest("role-id", "SUBSCRIPTION", null, "subscription-id", null, null, null, null));

        Assert.Null(result);
        Assert.False(repository.AssignCalled);
    }

    [Fact]
    public async Task Rbac_rejects_expiry_before_effective_time()
    {
        var repository = new RbacRepositoryFake();
        var command = new RbacCommand(repository);
        var effective = new DateTime(2026, 11, 26);

        var result = await command.AssignRoleAsync(
            "actor-id",
            "user-id",
            new AssignRoleRequest("role-id", "APPLICATION", null, null, "application-id", effective, effective, null));

        Assert.Null(result);
        Assert.False(repository.AssignCalled);
    }

    [Fact]
    public async Task Profile_update_rejects_oversized_fields()
    {
        var repository = new AccountRepositoryFake();
        var command = new AccountCommand(repository, new FakePasswordHasher(), new PasswordVerifierFake(true));

        var updated = await command.UpdateProfileAsync("user-id", new UpdateProfileRequest(null, null, new string('x', 201), null));

        Assert.False(updated);
        Assert.False(repository.ProfileUpdated);
    }

    [Fact]
    public async Task Password_change_requires_current_password_and_minimum_length()
    {
        var repository = new AccountRepositoryFake();
        var command = new AccountCommand(repository, new FakePasswordHasher(), new PasswordVerifierFake(false));

        var changed = await command.ChangePasswordAsync("user-id", new ChangePasswordRequest("wrong", "StrongPassword123!"));

        Assert.False(changed);
        Assert.False(repository.PasswordChanged);

        var invalidLength = await command.ChangePasswordAsync("user-id", new ChangePasswordRequest("current", "short"));
        Assert.False(invalidLength);
    }

    [Fact]
    public async Task Email_change_normalizes_address_and_uses_secure_request_token()
    {
        var repository = new AccountRepositoryFake();
        var command = new AccountCommand(repository, new FakePasswordHasher(), new PasswordVerifierFake(true));

        var result = await command.RequestEmailChangeAsync("user-id", "  Alex.Morgan@Example.Test  ");

        Assert.True(result.Success);
        Assert.NotNull(result.RawToken);
        Assert.Equal("alex.morgan@example.test", repository.RequestedEmail);
        Assert.Equal(64, repository.RequestedTokenHash?.Length);
    }

    [Fact]
    public async Task Account_status_rejects_unknown_values()
    {
        var repository = new AccountRepositoryFake();
        var command = new AccountCommand(repository, new FakePasswordHasher(), new PasswordVerifierFake(true));

        var changed = await command.SetUserStatusAsync("actor-id", "user-id", "DELETED");

        Assert.False(changed);
        Assert.False(repository.StatusChanged);
    }

    [Fact]
    public async Task Audit_command_sanitizes_control_characters_and_sensitive_keys()
    {
        var service = new AuditServiceFake();
        var command = new AuditCommand(service);

        await command.WriteAsync(new AuditWriteRequest(
            "LOGIN_FAILED\n", "LOGIN", "user-id", "actor-id", null, null, "USER", "user-id",
            "FAILURE", "127.0.0.1", "agent\r\ndata", "correlation-id",
            new Dictionary<string, string?>
            {
                ["reason"] = "bad\ncredentials",
                ["password"] = "not-audit-safe"
            }));

        Assert.Equal("LOGIN_FAILED", service.Request?.EventType);
        Assert.Equal("bad credentials", service.Request?.Metadata?["reason"]);
        Assert.False(service.Request?.Metadata?.ContainsKey("password") == true);
    }

    [Fact]
    public async Task Audit_search_limits_page_size()
    {
        var service = new AuditServiceFake();
        var command = new AuditCommand(service);

        await command.SearchAsync(new AuditSearchRequest(null, null, null, null, null, null, null, null, 1, 1000));

        Assert.Equal(100, service.LastSearch?.PageSize);
    }

    [Fact]
    public void Missing_connection_configuration_returns_empty()
    {
        var configuration = new ConfigurationManager();

        var connection = DependencyInjection.ResolveConnectionString(configuration, "Database:Auth:ConnectionString", "NEXA_AUTH_DATABASE_URL_DO_NOT_USE", "nexa_auth");

        Assert.True(string.IsNullOrWhiteSpace(connection));
    }
}

internal sealed class EmailSenderFake : IEmailSender
{
    public bool Sent { get; private set; }

    public Task SendAsync(string to, string subject, string textBody, string htmlBody, CancellationToken cancellationToken = default)
    {
        Sent = true;
        return Task.CompletedTask;
    }
}

internal sealed class VerificationRepositoryFake : IVerificationRepository
{
    private readonly bool userExists;

    public VerificationRepositoryFake(bool userExists)
    {
        this.userExists = userExists;
    }

    public string? LastTokenHash { get; private set; }

    public Task<bool> UserExistsAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(userExists);
    public Task<bool> CreatePasswordResetTokenAsync(string email, string tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default)
    {
        LastTokenHash = tokenHash;
        return Task.FromResult(true);
    }
    public Task<bool> CreateEmailVerificationTokenAsync(string email, string tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default)
    {
        LastTokenHash = tokenHash;
        return Task.FromResult(true);
    }
    public Task<string?> ConsumePasswordResetAsync(string email, string tokenHash, string newPasswordHash, CancellationToken cancellationToken = default)
    {
        LastTokenHash = tokenHash;
        return Task.FromResult<string?>(Guid.NewGuid().ToString());
    }
    public Task<bool> VerifyEmailAsync(string email, string tokenHash, CancellationToken cancellationToken = default)
    {
        LastTokenHash = tokenHash;
        return Task.FromResult(true);
    }
}

internal sealed class AccountRepositoryFake : IAccountRepository
{
    public bool ProfileUpdated { get; private set; }
    public bool PasswordChanged { get; private set; }
    public bool StatusChanged { get; private set; }
    public string? RequestedEmail { get; private set; }
    public string? RequestedTokenHash { get; private set; }

    public Task<AuthProfileDto?> GetProfileAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult<AuthProfileDto?>(null);
    public Task<bool> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        ProfileUpdated = true;
        return Task.FromResult(true);
    }
    public Task<bool> ChangePasswordAsync(string userId, string currentPasswordHash, string newPasswordHash, CancellationToken cancellationToken = default)
    {
        PasswordChanged = true;
        return Task.FromResult(true);
    }
    public Task<bool> RequestEmailChangeAsync(string userId, string newEmail, string verificationTokenHash, DateTime expiresAt, CancellationToken cancellationToken = default)
    {
        RequestedEmail = newEmail;
        RequestedTokenHash = verificationTokenHash;
        return Task.FromResult(true);
    }
    public Task<PagedUserSearchResultDto> SearchUsersAsync(UserSearchRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult(new PagedUserSearchResultDto(Array.Empty<UserSearchResultDto>(), request.Page, request.PageSize, 0));
    public Task<bool> SetUserStatusAsync(string actorId, string userId, string status, CancellationToken cancellationToken = default)
    {
        StatusChanged = true;
        return Task.FromResult(true);
    }
    public Task<string?> GetPasswordHashAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult<string?>("$2b$12$test-placeholder");
    public Task<AdminCreateUserResponse?> CreateUserAsync(string actorId, AdminCreateUserRequest request, string passwordHash, string initialPassword, CancellationToken cancellationToken = default)
        => Task.FromResult<AdminCreateUserResponse?>(new AdminCreateUserResponse(Guid.NewGuid().ToString(), "NEX-TEST1234567890", request.Email, "ACTIVE", initialPassword));
    public Task<bool> EditUserAsync(string actorId, string userId, AdminEditUserRequest request, CancellationToken cancellationToken = default) => Task.FromResult(true);
    public Task<bool> AdminResetPasswordAsync(string actorId, string userId, string passwordHash, CancellationToken cancellationToken = default) => Task.FromResult(true);
}

internal sealed class AuditServiceFake : IAuditService
{
    public AuditWriteRequest? Request { get; private set; }
    public AuditSearchRequest? LastSearch { get; private set; }

    public Task WriteAsync(AuditWriteRequest request, CancellationToken cancellationToken = default)
    {
        Request = request;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<AuditEntryDto>> SearchAsync(AuditSearchRequest request, CancellationToken cancellationToken = default)
    {
        LastSearch = request;
        return Task.FromResult<IReadOnlyCollection<AuditEntryDto>>(Array.Empty<AuditEntryDto>());
    }
}

internal sealed class RbacRepositoryFake : IRbacRepository
{
    public bool AssignCalled { get; private set; }

    public Task<IReadOnlyCollection<RoleDto>> ListRolesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyCollection<RoleDto>>(Array.Empty<RoleDto>());
    public Task<IReadOnlyCollection<RoleAssignmentDto>> ListAssignmentsAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyCollection<RoleAssignmentDto>>(Array.Empty<RoleAssignmentDto>());
    public Task<EffectivePermissionsDto> GetEffectivePermissionsAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult(new EffectivePermissionsDto(false, Array.Empty<string>(), Array.Empty<RoleAssignmentDto>()));
    public Task<RoleAssignmentDto?> AssignRoleAsync(string actorId, string userId, AssignRoleRequest request, CancellationToken cancellationToken = default)
    {
        AssignCalled = true;
        return Task.FromResult<RoleAssignmentDto?>(null);
    }
    public Task<bool> RevokeRoleAsync(string actorId, string userId, Guid assignmentId, string? reason, CancellationToken cancellationToken = default)
        => Task.FromResult(true);
    public Task<bool> AssignPermissionToRoleAsync(string actorId, string roleId, string permissionId, CancellationToken cancellationToken = default)
        => Task.FromResult(true);
    public Task<bool> RevokePermissionFromRoleAsync(string actorId, string roleId, string permissionId, CancellationToken cancellationToken = default)
        => Task.FromResult(true);
}

internal sealed class ExternalIdentityRepositoryFake : IExternalIdentityRepository
{
    private readonly bool reject;

    public ExternalIdentityRepositoryFake(bool reject)
    {
        this.reject = reject;
    }

    public bool Called { get; private set; }
    public ExternalLoginRequest? Request { get; private set; }

    public Task<ExternalLoginResponse?> AuthenticateAsync(ExternalLoginRequest request, CancellationToken cancellationToken = default)
    {
        Called = true;
        Request = request;
        return Task.FromResult<ExternalLoginResponse?>(reject ? null : new ExternalLoginResponse(
            Guid.NewGuid().ToString(),
            "NEX-TEST1234567890",
            request.Email!,
            "PENDING",
            0,
            true,
            null,
            null,
            null));
    }
}

internal sealed class TokenServiceFake : ITokenService
{
    public Task<IssuedTokens?> IssueAsync(string userId, string applicationCode, CancellationToken cancellationToken = default)
        => Task.FromResult<IssuedTokens?>(null);

    public Task<IssuedTokens?> RefreshAsync(string refreshTokenId, string refreshToken, CancellationToken cancellationToken = default)
        => Task.FromResult<IssuedTokens?>(null);

    public Task<bool> RevokeAsync(string refreshTokenId, string? userId, string? refreshToken, CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    public Task RevokeUserFamilyAsync(string userId, string applicationId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

internal sealed class PasswordVerifierFake : IPasswordVerifier
{
    private readonly bool valid;

    public PasswordVerifierFake(bool valid)
    {
        this.valid = valid;
    }

    public bool Verify(string password, string passwordHash) => valid;
}

internal sealed class LoginRepositoryFake : ILoginRepository
{
    private readonly LoginRecord? record;

    public LoginRepositoryFake(string status, string passwordHash, bool passwordValid)
    {
        record = new LoginRecord(
            Guid.NewGuid().ToString(),
            "NEX-TEST1234567890",
            "alex.morgan@example.test",
            "Alex Morgan",
            passwordHash,
            status,
            3);
    }

    public string? RequestedEmail { get; private set; }
    public bool LastLoginUpdated { get; private set; }

    public Task<LoginRecord?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        RequestedEmail = email;
        return Task.FromResult(record);
    }

    public Task UpdateLastLoginAsync(string userId, DateTime lastLoginAt, CancellationToken cancellationToken = default)
    {
        LastLoginUpdated = true;
        return Task.CompletedTask;
    }

    public Task RecordLoginAuditAsync(string? userId, string action, DateTime occurredAt, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

internal sealed class FakePasswordHasher : IPasswordHasher
{
    public int LastWorkFactor { get; private set; }

    public string HashPassword(string password, int workFactor = 10)
    {
        LastWorkFactor = workFactor;
        return workFactor == 12
        ? "$2b$12$test-compatible-placeholder"
        : "$2b$10$test-compatible-placeholder";
    }
}

internal sealed class FakeRegistrationRepository : IRegistrationRepository
{
    public bool EmailExists { get; init; }
    public bool RegisterCalled { get; private set; }
    public string? RegisteredEmail { get; private set; }
    public string RegisteredUserNumber { get; private set; } = string.Empty;
    public RegisterUserRequest? RegisteredRequest { get; private set; }

    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(EmailExists);

    public Task<RegisterUserResponse?> RegisterAsync(RegisterUserRequest request, string normalizedEmail, string passwordHash, string userNumber, CancellationToken cancellationToken = default)
    {
        RegisterCalled = true;
        RegisteredEmail = normalizedEmail;
        RegisteredRequest = request;
        RegisteredUserNumber = userNumber;
        return Task.FromResult<RegisterUserResponse?>(new RegisterUserResponse(Guid.NewGuid().ToString(), userNumber, normalizedEmail, "ACTIVE", false));
    }
}
