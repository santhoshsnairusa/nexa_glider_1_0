namespace NexaService.Application.Features.Apps;

public sealed record RegisterReleaseRequest(
    string Version,
    DateTime? PlannedReleaseDate,
    string? Description,
    string? ReleaseNotes);

public sealed record UpdateReleaseRequest(
    DateTime? PlannedReleaseDate,
    string? Status,
    string? Description,
    string? ReleaseNotes);

public sealed record ApplicationReleaseDto(
    string Id,
    string ApplicationId,
    string Version,
    DateTime? PlannedReleaseDate,
    DateTime? ActualReleaseDate,
    string Status,
    string? Description,
    string? ReleaseNotes,
    string CreatedByUserId,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string Environment,
    bool IsPublic);

public sealed record ApplicationUserDto(
    string Id,
    string ApplicationId,
    string NexaAuthUserId,
    string CreatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record ReleaseOperationResult(ApplicationReleaseDto? Release, string? ErrorCode);

public interface IApplicationReleaseRepository
{
    Task<IReadOnlyCollection<ApplicationReleaseDto>> ListAsync(string applicationId, CancellationToken cancellationToken);
    Task<ApplicationReleaseDto?> GetAsync(string applicationId, string releaseId, CancellationToken cancellationToken);
    Task<ReleaseOperationResult> CreateAsync(string applicationId, RegisterReleaseRequest request, string creatorId, CancellationToken cancellationToken);
    Task<ReleaseOperationResult> UpdateAsync(string applicationId, string releaseId, UpdateReleaseRequest request, CancellationToken cancellationToken);
    Task<ReleaseOperationResult> PublishAsync(string applicationId, string releaseId, string editorId, CancellationToken cancellationToken);
    Task<ReleaseOperationResult> RollbackAsync(string applicationId, string releaseId, string editorId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<ApplicationUserDto>> ListUsersAsync(string applicationId, CancellationToken cancellationToken);
}

public sealed class ApplicationReleaseCommand
{
    private readonly IApplicationReleaseRepository repository;

    private static readonly HashSet<string> AllowedStatuses = new(StringComparer.Ordinal)
    {
        "PLANNED", "DEVELOPMENT", "TESTING", "READY", "RELEASED", "ROLLED_BACK", "CANCELLED"
    };

    public ApplicationReleaseCommand(IApplicationReleaseRepository repository)
    {
        this.repository = repository;
    }

    public Task<IReadOnlyCollection<ApplicationReleaseDto>> ListAsync(string applicationId, CancellationToken cancellationToken)
        => repository.ListAsync(applicationId, cancellationToken);

    public Task<IReadOnlyCollection<ApplicationUserDto>> ListUsersAsync(string applicationId, CancellationToken cancellationToken)
        => repository.ListUsersAsync(applicationId, cancellationToken);

    public Task<ReleaseOperationResult> CreateAsync(string applicationId, RegisterReleaseRequest request, string creatorId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(applicationId))
            return Task.FromResult<ReleaseOperationResult>(new(null, "APPLICATION_NOT_FOUND"));
        if (!System.Text.RegularExpressions.Regex.IsMatch(request.Version ?? string.Empty,
                @"^(\d+)\.(\d+)\.(\d+)$"))
            return Task.FromResult<ReleaseOperationResult>(new(null, "INVALID_VERSION"));
        if (string.IsNullOrWhiteSpace(creatorId))
            return Task.FromResult<ReleaseOperationResult>(new(null, "CREATOR_REQUIRED"));

        return repository.CreateAsync(applicationId, request, creatorId, cancellationToken);
    }

    public Task<ReleaseOperationResult> UpdateAsync(string applicationId, string releaseId, UpdateReleaseRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(applicationId) || string.IsNullOrWhiteSpace(releaseId))
            return Task.FromResult<ReleaseOperationResult>(new(null, "RELEASE_NOT_FOUND"));
        if (!string.IsNullOrWhiteSpace(request.Status) &&
            !AllowedStatuses.Contains(request.Status.Trim().ToUpperInvariant()))
            return Task.FromResult<ReleaseOperationResult>(new(null, "INVALID_STATUS"));

        return repository.UpdateAsync(applicationId, releaseId, request, cancellationToken);
    }

    public Task<ReleaseOperationResult> PublishAsync(string applicationId, string releaseId, string editorId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(applicationId) || string.IsNullOrWhiteSpace(releaseId))
            return Task.FromResult<ReleaseOperationResult>(new(null, "RELEASE_NOT_FOUND"));
        if (string.IsNullOrWhiteSpace(editorId))
            return Task.FromResult<ReleaseOperationResult>(new(null, "EDITOR_REQUIRED"));

        return repository.PublishAsync(applicationId, releaseId, editorId, cancellationToken);
    }

    public Task<ReleaseOperationResult> RollbackAsync(string applicationId, string releaseId, string editorId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(applicationId) || string.IsNullOrWhiteSpace(releaseId))
            return Task.FromResult<ReleaseOperationResult>(new(null, "RELEASE_NOT_FOUND"));
        if (string.IsNullOrWhiteSpace(editorId))
            return Task.FromResult<ReleaseOperationResult>(new(null, "EDITOR_REQUIRED"));

        return repository.RollbackAsync(applicationId, releaseId, editorId, cancellationToken);
    }
}
