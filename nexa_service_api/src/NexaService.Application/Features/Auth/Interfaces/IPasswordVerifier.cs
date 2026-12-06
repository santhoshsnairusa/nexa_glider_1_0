namespace NexaService.Application.Features.Auth.Interfaces;

public interface IPasswordVerifier
{
    bool Verify(string password, string passwordHash);
}
