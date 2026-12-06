namespace NexaService.Application.Features.Auth.DTOs;

public sealed record RegisterUserResponse(
    string Id,
    string UserNumber,
    string Email,
    string Status,
    bool EmailVerified);
