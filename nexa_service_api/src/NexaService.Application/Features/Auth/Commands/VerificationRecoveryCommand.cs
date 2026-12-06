using System.Security.Cryptography;
using System.Text;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Application.Features.Auth.Commands;

public sealed class VerificationRecoveryCommand
{
    private readonly IVerificationRepository repository;
    private readonly IEmailSender emailSender;
    private readonly IPasswordHasher passwordHasher;

    public VerificationRecoveryCommand(
        IVerificationRepository repository,
        IEmailSender emailSender,
        IPasswordHasher passwordHasher)
    {
        this.repository = repository;
        this.emailSender = emailSender;
        this.passwordHasher = passwordHasher;
    }

    public async Task<RecoveryResult> ForgotPasswordAsync(string email, string publicBaseUrl, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(email);
        if (string.IsNullOrWhiteSpace(normalizedEmail))
        {
            return RecoveryResult.Success();
        }

        if (await repository.UserExistsAsync(normalizedEmail, cancellationToken))
        {
            var expiresAt = DateTime.UtcNow.AddMinutes(15);
            var rawToken = GenerateRawToken();
            var tokenHash = HashToken(rawToken);
            await repository.CreatePasswordResetTokenAsync(normalizedEmail, tokenHash, expiresAt, cancellationToken);
            var resetLink = BuildLink(publicBaseUrl, "/reset-password", normalizedEmail, rawToken);

            await emailSender.SendAsync(
                normalizedEmail,
                "Reset your NexAware Password",
                $"Reset your password: {resetLink}",
                $"<p>Reset your password:</p><p><a href=\"{resetLink}\">Reset Password</a></p><p>This link expires in 15 minutes.</p>",
                cancellationToken);
        }

        return RecoveryResult.Success();
    }

    public async Task<RecoveryResult> ResetPasswordAsync(string email, string rawToken, string password, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(email);
        if (string.IsNullOrWhiteSpace(normalizedEmail) || string.IsNullOrWhiteSpace(rawToken) || password.Length < 8)
        {
            return RecoveryResult.Invalid();
        }

        var passwordHash = passwordHasher.HashPassword(password, 12);
        var consumed = await repository.ConsumePasswordResetAsync(normalizedEmail, HashToken(rawToken), passwordHash, cancellationToken);
        return consumed is null
            ? RecoveryResult.Invalid()
            : RecoveryResult.Success();
    }

    public async Task<RecoveryResult> VerifyEmailAsync(string email, string rawToken, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(email);
        if (string.IsNullOrWhiteSpace(normalizedEmail) || string.IsNullOrWhiteSpace(rawToken))
        {
            return RecoveryResult.Invalid();
        }

        return await repository.VerifyEmailAsync(normalizedEmail, HashToken(rawToken), cancellationToken)
            ? RecoveryResult.Success()
            : RecoveryResult.Invalid();
    }

    public async Task<RecoveryResult> ResendVerificationAsync(string email, string publicBaseUrl, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(email);
        if (string.IsNullOrWhiteSpace(normalizedEmail))
        {
            return RecoveryResult.Success();
        }

        if (await repository.UserExistsAsync(normalizedEmail, cancellationToken))
        {
            var expiresAt = DateTime.UtcNow.AddMinutes(15);
            var rawToken = GenerateRawToken();
            await repository.CreateEmailVerificationTokenAsync(normalizedEmail, HashToken(rawToken), expiresAt, cancellationToken);

            var verificationLink = BuildLink(publicBaseUrl, "/verify-email", normalizedEmail, rawToken);
            await emailSender.SendAsync(
                normalizedEmail,
                "Verify your NexAware email",
                $"Verify your email: {verificationLink}",
                $"<p>Verify your email:</p><p><a href=\"{verificationLink}\">Verify Email</a></p><p>This link expires in 15 minutes.</p>",
                cancellationToken);
        }

        return RecoveryResult.Success();
    }

    private static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? string.Empty;

    private static string GenerateRawToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    private static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string BuildLink(string publicBaseUrl, string path, string email, string token)
    {
        var baseUri = publicBaseUrl.TrimEnd('/');
        return $"{baseUri}{path}?token={Uri.EscapeDataString(token)}&email={Uri.EscapeDataString(email)}";
    }
}

public sealed record RecoveryResult
{
    public bool IsSuccess { get; init; }
    public static RecoveryResult Success() => new() { IsSuccess = true };
    public static RecoveryResult Invalid() => new() { IsSuccess = false };
}
