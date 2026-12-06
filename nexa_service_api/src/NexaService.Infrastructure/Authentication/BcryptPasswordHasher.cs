using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Infrastructure.Authentication;

public sealed class BcryptPasswordHasher : IPasswordHasher
{
    public string HashPassword(string password, int workFactor = 10)
    {
        return BCrypt.Net.BCrypt.HashPassword(password, workFactor);
    }
}
