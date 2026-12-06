using System.Text.Json;

namespace NexaService.Application.Features.Apps;

public sealed record CreateApplicationSubscriptionRequest(
    string ApplicationId,
    string TenantId,
    string PackageId,
    DateTime SubscriptionStart,
    DateTime? SubscriptionEnd,
    int? LicensedUserLimit,
    string? Status,
    string? BillingPeriod,
    decimal? PriceAgreed,
    string? Currency,
    string? ExternalBillingReference);

public sealed record ApplicationSubscriptionDto(
    string Id,
    string ApplicationId,
    string TenantId,
    string PackageId,
    DateTime SubscriptionStart,
    DateTime? SubscriptionEnd,
    int LicensedUserLimit,
    string Status,
    string? ExternalBillingReference,
    string? BillingPeriod,
    decimal? PriceAgreed,
    string? Currency,
    string? SubscriberUserId,
    int? UserCount,
    DateTime? RenewalDate,
    DateTime? TrialEndsAt,
    string PaymentStatus,
    string ApprovalStatus,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string? TenantName = null,
    string? TenantCode = null,
    string? PackageCode = null,
    string? PackageName = null,
    string? PackageTier = null,
    string? ApplicationName = null,
    int ActiveAllocationCount = 0);

public sealed record CreateApplicationAllocationRequest(
    string ApplicationId,
    string SubscriptionId,
    string TenantId,
    string UserId,
    string? RoleId,
    DateTime AllocationStart,
    DateTime? AllocationEnd);

public sealed record ApplicationAllocationDto(
    string Id,
    string ApplicationId,
    string SubscriptionId,
    string TenantId,
    string UserId,
    string? RoleId,
    DateTime AllocationStart,
    DateTime? AllocationEnd,
    string ApprovalStatus,
    string AllocationStatus,
    string? AllocatedBy,
    DateTime? AllocatedAt,
    string? ApprovedBy,
    DateTime? ApprovedAt,
    string? RevokedBy,
    DateTime? RevokedAt,
    string? Remarks,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string? TenantName = null,
    string? TenantCode = null,
    string? UserDisplayName = null,
    string? UserEmail = null,
    string? PackageId = null,
    string? PackageName = null);

public sealed record SubscriptionOperationResult(ApplicationSubscriptionDto? Subscription, string? ErrorCode);
public sealed record AllocationOperationResult(ApplicationAllocationDto? Allocation, string? ErrorCode);

public interface IApplicationSubscriptionRepository
{
    Task<IReadOnlyCollection<ApplicationSubscriptionDto>> ListAsync(string? applicationId, string? tenantId, CancellationToken cancellationToken);
    Task<SubscriptionOperationResult> CreateAsync(CreateApplicationSubscriptionRequest request, string actorId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<ApplicationAllocationDto>> ListAllocationsAsync(string applicationId, CancellationToken cancellationToken);
    Task<AllocationOperationResult> CreateAllocationAsync(CreateApplicationAllocationRequest request, string actorId, CancellationToken cancellationToken);
    Task<AllocationOperationResult> RevokeAllocationAsync(string allocationId, string actorId, CancellationToken cancellationToken);
}

public sealed class ApplicationSubscriptionCommand
{
    private readonly IApplicationSubscriptionRepository repository;
    private readonly IAuthTenantRepository? authTenants;

    private static readonly HashSet<string> SubscriptionStatuses = new(StringComparer.Ordinal)
    {
        "PENDING", "ACTIVE", "SUSPENDED", "EXPIRED", "CANCELLED", "TRIAL", "PENDING_PAYMENT", "PENDING_APPROVAL", "QUOTE_REQUESTED"
    };

    public ApplicationSubscriptionCommand(
        IApplicationSubscriptionRepository repository,
        IAuthTenantRepository? authTenants = null)
    {
        this.repository = repository;
        this.authTenants = authTenants;
    }

    public async Task<IReadOnlyCollection<ApplicationSubscriptionDto>> ListAsync(string? applicationId, string? tenantId, CancellationToken cancellationToken)
    {
        var rows = await repository.ListAsync(applicationId, tenantId, cancellationToken);
        if (authTenants is null || rows.Count == 0)
            return rows;

        var tenants = await authTenants.ListTenantsAsync(null, null, null, cancellationToken);
        var tenantsById = tenants.ToDictionary(t => t.Id.ToString(), StringComparer.OrdinalIgnoreCase);

        return rows.Select(row =>
        {
            if (tenantsById.TryGetValue(row.TenantId, out var tenant))
            {
                return row with
                {
                    TenantName = tenant.Name,
                    TenantCode = tenant.Code
                };
            }
            return row;
        }).ToArray();
    }

    public Task<SubscriptionOperationResult> CreateAsync(CreateApplicationSubscriptionRequest request, string actorId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(request.ApplicationId, out _))
            return Task.FromResult(new SubscriptionOperationResult(null, "INVALID_APPLICATION_ID"));
        if (string.IsNullOrWhiteSpace(request.TenantId) || !Guid.TryParse(request.TenantId, out _))
            return Task.FromResult(new SubscriptionOperationResult(null, "INVALID_TENANT_ID"));
        if (string.IsNullOrWhiteSpace(request.PackageId))
            return Task.FromResult(new SubscriptionOperationResult(null, "PACKAGE_REQUIRED"));
        if (request.SubscriptionStart == default)
            return Task.FromResult(new SubscriptionOperationResult(null, "SUBSCRIPTION_START_REQUIRED"));
        if (request.SubscriptionEnd.HasValue && request.SubscriptionEnd <= request.SubscriptionStart)
            return Task.FromResult(new SubscriptionOperationResult(null, "INVALID_SUBSCRIPTION_PERIOD"));
        if (request.LicensedUserLimit.HasValue && request.LicensedUserLimit.Value < 0)
            return Task.FromResult(new SubscriptionOperationResult(null, "INVALID_LICENSED_USER_LIMIT"));

        var status = (request.Status ?? "ACTIVE").Trim().ToUpperInvariant();
        if (!SubscriptionStatuses.Contains(status))
            return Task.FromResult(new SubscriptionOperationResult(null, "INVALID_STATUS"));

        if (string.IsNullOrWhiteSpace(actorId))
            return Task.FromResult(new SubscriptionOperationResult(null, "ACTOR_REQUIRED"));

        return repository.CreateAsync(request with { Status = status }, actorId, cancellationToken);
    }

    public async Task<IReadOnlyCollection<ApplicationAllocationDto>> ListAllocationsAsync(string applicationId, CancellationToken cancellationToken)
    {
        var rows = await repository.ListAllocationsAsync(applicationId, cancellationToken);
        if (authTenants is null || rows.Count == 0)
            return rows;

        var tenants = await authTenants.ListTenantsAsync(null, null, null, cancellationToken);
        var tenantsById = tenants.ToDictionary(t => t.Id.ToString(), StringComparer.OrdinalIgnoreCase);
        var usersById = await authTenants.GetUsersByIdsAsync(rows.Select(r => r.UserId), cancellationToken);

        return rows.Select(row =>
        {
            tenantsById.TryGetValue(row.TenantId, out var tenant);
            usersById.TryGetValue(row.UserId, out var user);
            return row with
            {
                TenantName = tenant?.Name ?? row.TenantName,
                TenantCode = tenant?.Code ?? row.TenantCode,
                UserDisplayName = user?.DisplayName ?? row.UserDisplayName,
                UserEmail = user?.Email ?? row.UserEmail
            };
        }).ToArray();
    }

    public Task<AllocationOperationResult> CreateAllocationAsync(CreateApplicationAllocationRequest request, string actorId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(request.ApplicationId, out _))
            return Task.FromResult(new AllocationOperationResult(null, "INVALID_APPLICATION_ID"));
        if (string.IsNullOrWhiteSpace(request.SubscriptionId))
            return Task.FromResult(new AllocationOperationResult(null, "SUBSCRIPTION_REQUIRED"));
        if (string.IsNullOrWhiteSpace(request.TenantId) || !Guid.TryParse(request.TenantId, out _))
            return Task.FromResult(new AllocationOperationResult(null, "INVALID_TENANT_ID"));
        if (string.IsNullOrWhiteSpace(request.UserId) || !Guid.TryParse(request.UserId, out _))
            return Task.FromResult(new AllocationOperationResult(null, "INVALID_USER_ID"));
        if (request.AllocationStart == default)
            return Task.FromResult(new AllocationOperationResult(null, "ALLOCATION_START_REQUIRED"));
        if (request.AllocationEnd.HasValue && request.AllocationEnd <= request.AllocationStart)
            return Task.FromResult(new AllocationOperationResult(null, "INVALID_ALLOCATION_PERIOD"));
        if (string.IsNullOrWhiteSpace(actorId))
            return Task.FromResult(new AllocationOperationResult(null, "ACTOR_REQUIRED"));

        return repository.CreateAllocationAsync(request, actorId, cancellationToken);
    }

    public Task<AllocationOperationResult> RevokeAllocationAsync(string allocationId, string actorId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(allocationId))
            return Task.FromResult(new AllocationOperationResult(null, "ALLOCATION_NOT_FOUND"));
        if (string.IsNullOrWhiteSpace(actorId))
            return Task.FromResult(new AllocationOperationResult(null, "ACTOR_REQUIRED"));

        return repository.RevokeAllocationAsync(allocationId, actorId, cancellationToken);
    }
}
