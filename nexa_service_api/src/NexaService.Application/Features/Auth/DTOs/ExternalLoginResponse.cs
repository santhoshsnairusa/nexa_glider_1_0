namespace NexaService.Application.Features.Auth.DTOs;

public sealed record ExternalLoginResponse(
    string Id,
    string UserNumber,
    string Email,
    string Status,
    int AuthVersion,
    bool IsNewUser,
    string? AccessToken,
    string? RefreshTokenId,
    string? RefreshToken);
