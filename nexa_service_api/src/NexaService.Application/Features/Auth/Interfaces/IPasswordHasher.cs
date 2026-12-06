namespace NexaService.Application.Features.Auth.Interfaces;

public interface IPasswordHasher
{
    string HashPassword(string password, int workFactor = 10);
}
