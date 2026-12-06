using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Infrastructure.Authentication;

public sealed class BcryptPasswordVerifier : IPasswordVerifier
{
    public bool Verify(string password, string passwordHash)
    {
        return BCrypt.Net.BCrypt.Verify(password, passwordHash);
    }
}
