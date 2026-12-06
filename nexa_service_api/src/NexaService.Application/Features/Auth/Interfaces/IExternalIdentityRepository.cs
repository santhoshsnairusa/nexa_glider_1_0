using NexaService.Application.Features.Auth.DTOs;

namespace NexaService.Application.Features.Auth.Interfaces;

public interface IExternalIdentityRepository
{
    Task<ExternalLoginResponse?> AuthenticateAsync(
        ExternalLoginRequest request,
        CancellationToken cancellationToken = default);
}
