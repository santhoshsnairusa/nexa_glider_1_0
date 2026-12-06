namespace NexaService.Application.Features.Auth.DTOs;

public sealed record RegisterUserRequest(
    string FirstName,
    string LastName,
    string DisplayName,
    string Email,
    string Password);
