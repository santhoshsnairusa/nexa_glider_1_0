using System.ComponentModel.DataAnnotations;

namespace NexaService.Application.Features.Apps;

public sealed record RegisterApplicationRequest(
    string Name,
    string? Type,
    string? Description,
    string? Url,
    string? Logo,
    string? OwnerId,
    string? Status,
    string? ApplicationCategoryId = null,
    string? ApplicationTypeId = null,
    string? InitiativeTypeId = null);

public sealed record RegisteredApplicationDto(
    string Id,
    string Code,
    string Name,
    string? Description,
    string? Url,
    string? Logo,
    string Status,
    string ClientId,
    string OwnerId,
    string? Type,
    string CreatedBy,
    string UpdatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string? ApplicationCategoryId = null,
    string? ApplicationTypeId = null,
    string? InitiativeTypeId = null);

public sealed record ApplicationRegistrationResult(
    RegisteredApplicationDto? Application,
    string? ErrorCode);

public interface IApplicationRegistrationRepository
{
    Task<ApplicationRegistrationResult> RegisterAsync(
        RegisterApplicationRequest request,
        string creatorId,
        CancellationToken cancellationToken);
}

public sealed class ApplicationRegistrationCommand
{
    private readonly IApplicationRegistrationRepository repository;

    public ApplicationRegistrationCommand(IApplicationRegistrationRepository repository)
    {
        this.repository = repository;
    }

    public Task<ApplicationRegistrationResult> ExecuteAsync(
        RegisterApplicationRequest request,
        string creatorId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 200)
            return Task.FromResult<ApplicationRegistrationResult>(new(null, "INVALID_NAME"));

        if (string.IsNullOrWhiteSpace(creatorId))
            return Task.FromResult<ApplicationRegistrationResult>(new(null, "CREATOR_REQUIRED"));

        var ownerId = string.IsNullOrWhiteSpace(request.OwnerId) ? creatorId.Trim() : request.OwnerId.Trim();
        if (!Guid.TryParse(ownerId, out _))
            return Task.FromResult<ApplicationRegistrationResult>(new(null, "OWNER_REQUIRED"));

        if (request.Type is not null && request.Type.Trim().Length > 100)
            return Task.FromResult<ApplicationRegistrationResult>(new(null, "INVALID_TYPE"));

        if (request.Description is not null && request.Description.Length > 4000)
            return Task.FromResult<ApplicationRegistrationResult>(new(null, "INVALID_DESCRIPTION"));

        foreach (var lookupId in new[] { request.ApplicationCategoryId, request.ApplicationTypeId, request.InitiativeTypeId })
        {
            if (!string.IsNullOrWhiteSpace(lookupId) && !Guid.TryParse(lookupId.Trim(), out _))
                return Task.FromResult<ApplicationRegistrationResult>(new(null, "INVALID_LOOKUP_ID"));
        }

        if (!string.IsNullOrWhiteSpace(request.Url) &&
            (!Uri.TryCreate(request.Url.Trim(), UriKind.Absolute, out var uri) ||
             uri.Scheme is not ("http" or "https") || uri.Host.Length == 0))
            return Task.FromResult<ApplicationRegistrationResult>(new(null, "INVALID_URL"));

        if (!string.IsNullOrWhiteSpace(request.Logo) &&
            (request.Logo.Trim().Length > 2048 ||
             !Uri.TryCreate(request.Logo.Trim(), UriKind.Absolute, out var logo) ||
             logo.Scheme is not ("http" or "https") || logo.Host.Length == 0))
            return Task.FromResult<ApplicationRegistrationResult>(new(null, "INVALID_LOGO_URL"));

        if (!ApplicationStatusWorkflow.TryNormalizeCreateStatus(request.Status, out var normalizedStatus))
            return Task.FromResult<ApplicationRegistrationResult>(new(null, "INVALID_STATUS"));

        return repository.RegisterAsync(request with
        {
            OwnerId = ownerId,
            Status = normalizedStatus,
            ApplicationCategoryId = request.ApplicationCategoryId?.Trim(),
            ApplicationTypeId = request.ApplicationTypeId?.Trim(),
            InitiativeTypeId = request.InitiativeTypeId?.Trim()
        }, creatorId, cancellationToken);
    }
}
