using NexaService.Application.Features.Auth.DTOs;

namespace NexaService.Application.Features.Auth.Interfaces;

public interface IRegistrationRepository
{
    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default);

    Task<RegisterUserResponse?> RegisterAsync(
        RegisterUserRequest request,
        string normalizedEmail,
        string passwordHash,
        string userNumber,
        CancellationToken cancellationToken = default);
}
