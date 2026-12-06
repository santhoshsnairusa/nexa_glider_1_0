namespace NexaService.Application.Features.Auth.Interfaces;

public interface IVerificationRepository
{
    Task<bool> UserExistsAsync(string email, CancellationToken cancellationToken = default);
    Task<bool> CreatePasswordResetTokenAsync(string email, string tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default);
    Task<string?> ConsumePasswordResetAsync(string email, string tokenHash, string newPasswordHash, CancellationToken cancellationToken = default);
    Task<bool> VerifyEmailAsync(string email, string tokenHash, CancellationToken cancellationToken = default);
    Task<bool> CreateEmailVerificationTokenAsync(string email, string tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default);
}
