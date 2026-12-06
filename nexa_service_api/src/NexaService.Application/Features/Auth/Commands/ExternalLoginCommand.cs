using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Application.Features.Auth.Commands;

public sealed class ExternalLoginCommand
{
    private readonly IExternalIdentityRepository repository;
    private readonly ITokenService tokenService;

    public ExternalLoginCommand(IExternalIdentityRepository repository, ITokenService tokenService)
    {
        this.repository = repository;
        this.tokenService = tokenService;
    }

    public async Task<ExternalLoginResult> ExecuteAsync(ExternalLoginRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Provider is not ("google" or "microsoft-entra-id" or "linkedin") ||
            string.IsNullOrWhiteSpace(request.ProviderSubject))
        {
            return ExternalLoginResult.Failed("INVALID_EXTERNAL_IDENTITY");
        }

        var normalizedEmail = request.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedEmail))
        {
            return ExternalLoginResult.Failed("EMAIL_REQUIRED");
        }

        var response = await repository.AuthenticateAsync(
            request with { Email = normalizedEmail },
            cancellationToken);

        if (response is null)
        {
            return ExternalLoginResult.Failed("EMAIL_TAKEN_OR_NOT_LINKABLE");
        }

        if (response.Status != "ACTIVE" || string.IsNullOrWhiteSpace(request.ApplicationCode))
        {
            return ExternalLoginResult.Success(response);
        }

        var issued = await tokenService.IssueAsync(response.Id, request.ApplicationCode, cancellationToken);
        if (issued is null)
        {
            return ExternalLoginResult.Success(response);
        }

        return ExternalLoginResult.Success(response with
        {
            AccessToken = issued.AccessToken,
            RefreshTokenId = issued.RefreshTokenId,
            RefreshToken = issued.RefreshToken
        });
    }
}

public sealed record ExternalLoginResult
{
    public ExternalLoginResponse? Response { get; init; }
    public string? ErrorCode { get; init; }

    public static ExternalLoginResult Success(ExternalLoginResponse response) => new() { Response = response };
    public static ExternalLoginResult Failed(string code) => new() { ErrorCode = code };
}
