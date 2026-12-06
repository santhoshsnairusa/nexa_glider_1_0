namespace NexaService.Application.Features.Auth.DTOs;

public sealed record RefreshTokenRequest(string TokenId, string RefreshToken);
