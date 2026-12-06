namespace NexaService.Application.Features.Auth.Interfaces;

public sealed record IssuedTokens(string AccessToken, string RefreshTokenId, string RefreshToken);

public interface ITokenService
{
    Task<IssuedTokens?> IssueAsync(string userId, string applicationCode, CancellationToken cancellationToken = default);
    Task<IssuedTokens?> RefreshAsync(string refreshTokenId, string refreshToken, CancellationToken cancellationToken = default);
    Task<bool> RevokeAsync(string refreshTokenId, string? userId, string? refreshToken, CancellationToken cancellationToken = default);
    Task RevokeUserFamilyAsync(string userId, string applicationId, CancellationToken cancellationToken = default);
}
