namespace NexaService.Application.Features.Auth.DTOs;

public sealed record RevokeTokenRequest(string TokenId, string? RefreshToken);
