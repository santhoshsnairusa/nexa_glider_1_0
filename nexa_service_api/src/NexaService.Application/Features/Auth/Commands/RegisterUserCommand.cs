using System.Security.Cryptography;
using System.Text;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Application.Features.Auth.Commands;

public sealed class RegisterUserCommand
{
    private readonly IRegistrationRepository repository;
    private readonly IPasswordHasher passwordHasher;

    public RegisterUserCommand(IRegistrationRepository repository, IPasswordHasher passwordHasher)
    {
        this.repository = repository;
        this.passwordHasher = passwordHasher;
    }

    public async Task<RegisterUserResult> ExecuteAsync(RegisterUserRequest request, CancellationToken cancellationToken = default)
    {
        var firstName = request.FirstName?.Trim() ?? string.Empty;
        var lastName = request.LastName?.Trim() ?? string.Empty;
        var displayName = request.DisplayName?.Trim() ?? string.Empty;
        var email = NormalizeEmail(request.Email);
        var password = request.Password ?? string.Empty;

        if (firstName.Length == 0 || lastName.Length == 0 || displayName.Length == 0 ||
            email.Length == 0 || password.Length < 8)
        {
            return RegisterUserResult.InvalidInput();
        }

        if (await repository.EmailExistsAsync(email, cancellationToken))
        {
            return RegisterUserResult.EmailTaken();
        }

        var passwordHash = passwordHasher.HashPassword(password);
        var userNumber = GenerateUserNumber();

        var response = await repository.RegisterAsync(
            new RegisterUserRequest(firstName, lastName, displayName, email, password),
            email,
            passwordHash,
            userNumber,
            cancellationToken);

        if (response is null)
        {
            return RegisterUserResult.EmailTaken();
        }

        return RegisterUserResult.Success(response);
    }

    private static string NormalizeEmail(string? email)
    {
        return email?.Trim().ToLowerInvariant() ?? string.Empty;
    }

    private static string GenerateUserNumber()
    {
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var result = new StringBuilder("NEX-", 20);
        for (var i = 0; i < 16; i++)
        {
            result.Append(chars[RandomNumberGenerator.GetInt32(chars.Length)]);
        }
        return result.ToString();
    }
}

public sealed record RegisterUserResult
{
    public RegisterUserResponse? User { get; init; }
    public string? ErrorCode { get; init; }

    public static RegisterUserResult Success(RegisterUserResponse user) => new() { User = user };
    public static RegisterUserResult InvalidInput() => new() { ErrorCode = "INVALID_INPUT" };
    public static RegisterUserResult EmailTaken() => new() { ErrorCode = "EMAIL_TAKEN" };
}
