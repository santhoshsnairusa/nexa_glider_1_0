namespace NexaService.Application.Features.Auth.DTOs;

public sealed record LoginResponse(
    string Id,
    string UserNumber,
    string Email,
    string? DisplayName,
    string Status,
    int AuthVersion,
    string? AccessToken = null,
    string? RefreshTokenId = null,
    string? RefreshToken = null);
