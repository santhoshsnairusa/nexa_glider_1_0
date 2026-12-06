using System.Text.Json;

namespace NexaService.Application.Features.Apps;

public sealed record ApplicationAccessRequestDto(
    string Id,
    string ApplicationId,
    string TenantId,
    string UserId,
    string? RequestedRole,
    DateTime RequestedStart,
    DateTime? RequestedEnd,
    string Status,
    DateTime RequestedAt,
    string? ReviewedBy,
    DateTime? ReviewedAt,
    string? ReviewNotes);

public sealed record AccessValidationResult(
    bool Allowed,
    string? ReasonCode,
    string? Message,
    string? ApplicationCode,
    string? Role,
    IReadOnlyCollection<string>? Permissions,
    DateTime? AccessExpiresAt);

public sealed record RejectAccessRequestRequest(string? ReviewNotes);

public sealed record ValidateAccessRequest(string UserId, string ApplicationCode, string TenantId);

public sealed record EntitlementCheckRequest(
    string ApplicationCode,
    string FeatureCode,
    string TenantId,
    string? UserId,
    bool IncrementUsage,
    int UsageAmount);

public sealed record EntitlementCheckResult(
    bool Allowed,
    string FeatureCode,
    string? FeatureName,
    string? FeatureType,
    decimal? Limit,
    int Used,
    decimal? Remaining,
    string? Unit,
    string? DisplayValue,
    string? ReasonCode,
    string? Message);

public sealed record AccessRequestOperationResult(ApplicationAccessRequestDto? Request, string? ErrorCode);

public interface IApplicationAccessRepository
{
    Task<IReadOnlyCollection<ApplicationAccessRequestDto>> ListAsync(string? status, CancellationToken cancellationToken);
    Task<AccessRequestOperationResult> ApproveAsync(string requestId, string operatorId, CancellationToken cancellationToken);
    Task<AccessRequestOperationResult> RejectAsync(string requestId, string operatorId, string? reviewNotes, CancellationToken cancellationToken);
    Task<AccessValidationResult> ValidateAccessAsync(string userId, string applicationCode, string tenantId, CancellationToken cancellationToken);
    Task<EntitlementCheckResult> CheckEntitlementAsync(EntitlementCheckRequest request, CancellationToken cancellationToken);
}

public sealed class ApplicationAccessCommand
{
    private readonly IApplicationAccessRepository repository;

    public ApplicationAccessCommand(IApplicationAccessRepository repository)
    {
        this.repository = repository;
    }

    public Task<IReadOnlyCollection<ApplicationAccessRequestDto>> ListAsync(string? status, CancellationToken cancellationToken)
        => repository.ListAsync(status, cancellationToken);

    public Task<AccessRequestOperationResult> ApproveAsync(string requestId, string operatorId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(requestId))
            return Task.FromResult(new AccessRequestOperationResult(null, "ACCESS_REQUEST_NOT_FOUND"));
        if (string.IsNullOrWhiteSpace(operatorId))
            return Task.FromResult(new AccessRequestOperationResult(null, "ACTOR_REQUIRED"));
        return repository.ApproveAsync(requestId, operatorId, cancellationToken);
    }

    public Task<AccessRequestOperationResult> RejectAsync(string requestId, string operatorId, string? reviewNotes, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(requestId))
            return Task.FromResult(new AccessRequestOperationResult(null, "ACCESS_REQUEST_NOT_FOUND"));
        if (string.IsNullOrWhiteSpace(operatorId))
            return Task.FromResult(new AccessRequestOperationResult(null, "ACTOR_REQUIRED"));
        return repository.RejectAsync(requestId, operatorId, reviewNotes, cancellationToken);
    }

    public Task<AccessValidationResult> ValidateAccessAsync(string userId, string applicationCode, string tenantId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId) || !Guid.TryParse(userId, out _))
            return Task.FromResult(new AccessValidationResult(false, "INVALID_PAYLOAD", "User ID is invalid", null, null, Array.Empty<string>(), null));
        if (string.IsNullOrWhiteSpace(applicationCode))
            return Task.FromResult(new AccessValidationResult(false, "INVALID_PAYLOAD", "Application code is required", null, null, Array.Empty<string>(), null));
        if (string.IsNullOrWhiteSpace(tenantId) || !Guid.TryParse(tenantId, out _))
            return Task.FromResult(new AccessValidationResult(false, "INVALID_PAYLOAD", "Tenant ID is invalid", null, null, Array.Empty<string>(), null));

        return repository.ValidateAccessAsync(userId, applicationCode.Trim().ToUpperInvariant(), tenantId, cancellationToken);
    }

    public Task<EntitlementCheckResult> CheckEntitlementAsync(EntitlementCheckRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ApplicationCode))
            return Task.FromResult(new EntitlementCheckResult(false, request.FeatureCode, null, null, null, 0, null, null, null, "INVALID_PAYLOAD", "Application code is required"));
        if (string.IsNullOrWhiteSpace(request.FeatureCode))
            return Task.FromResult(new EntitlementCheckResult(false, request.FeatureCode, null, null, null, 0, null, null, null, "INVALID_PAYLOAD", "Feature code is required"));
        if (string.IsNullOrWhiteSpace(request.TenantId) || !Guid.TryParse(request.TenantId, out _))
            return Task.FromResult(new EntitlementCheckResult(false, request.FeatureCode, null, null, null, 0, null, null, null, "INVALID_PAYLOAD", "Tenant ID is invalid"));
        if (request.UsageAmount < 0)
            return Task.FromResult(new EntitlementCheckResult(false, request.FeatureCode.Trim().ToUpperInvariant(), null, null, null, 0, null, null, null, "INVALID_PAYLOAD", "Usage amount is invalid"));

        return repository.CheckEntitlementAsync(request with
        {
            ApplicationCode = request.ApplicationCode.Trim().ToUpperInvariant(),
            FeatureCode = request.FeatureCode.Trim().ToUpperInvariant(),
            UsageAmount = request.UsageAmount == 0 ? 1 : request.UsageAmount
        }, cancellationToken);
    }
}
