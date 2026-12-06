namespace NexaService.Application.Features.Auth.DTOs;

public sealed record ExternalLoginRequest(
    string Provider,
    string ProviderSubject,
    string? Email,
    string? DisplayName,
    string? GivenName,
    string? FamilyName,
    string? ProfileImageUrl,
    string? ApplicationCode);
