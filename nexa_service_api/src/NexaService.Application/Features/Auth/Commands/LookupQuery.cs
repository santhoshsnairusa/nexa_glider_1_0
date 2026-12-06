using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Application.Features.Auth.Commands;

public sealed class LookupQuery(ILookupRepository repository)
{
    private static readonly HashSet<string> ManagedCategories = new(StringComparer.Ordinal)
    {
        "APPLICATION_CATEGORY", "APPLICATION_TYPE", "INITIATIVE_TYPE", "APPLICATION_STATUS", "PACKAGE_TIER", "SUBSCRIBER_TYPE"
    };

    public Task<LookupCategoryDto?> GetActiveCategoryAsync(string code, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Task.FromResult<LookupCategoryDto?>(null);

        return repository.GetActiveCategoryAsync(code.Trim().ToUpperInvariant(), cancellationToken);
    }

    public Task<LookupCategoryDto?> GetManagedCategoryAsync(string code, CancellationToken cancellationToken)
    {
        var normalized = code?.Trim().ToUpperInvariant() ?? string.Empty;
        return ManagedCategories.Contains(normalized)
            ? repository.GetManagedCategoryAsync(normalized, cancellationToken)
            : Task.FromResult<LookupCategoryDto?>(null);
    }

    public Task<LookupWriteResult> CreateValueAsync(string categoryCode, CreateLookupValueRequest request, string actorId, CancellationToken cancellationToken)
    {
        var normalized = categoryCode?.Trim().ToUpperInvariant() ?? string.Empty;
        var code = request.Code?.Trim().ToUpperInvariant() ?? string.Empty;
        var name = request.DisplayName?.Trim() ?? string.Empty;
        if (!ManagedCategories.Contains(normalized) || code.Length is < 1 or > 64 ||
            !System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Z][A-Z0-9_]*$") ||
            name.Length is < 1 or > 200 || request.SortOrder < 0 || string.IsNullOrWhiteSpace(actorId))
            return Task.FromResult(new LookupWriteResult(null, "INVALID_INPUT"));

        return repository.CreateValueAsync(normalized, request with { Code = code, DisplayName = name }, actorId, cancellationToken);
    }

    public Task<LookupWriteResult> UpdateValueAsync(string categoryCode, Guid id, UpdateLookupValueRequest request, string actorId, CancellationToken cancellationToken)
    {
        var normalized = categoryCode?.Trim().ToUpperInvariant() ?? string.Empty;
        var name = request.DisplayName?.Trim() ?? string.Empty;
        if (!ManagedCategories.Contains(normalized) || id == Guid.Empty || name.Length is < 1 or > 200 ||
            request.SortOrder < 0 || string.IsNullOrWhiteSpace(actorId))
            return Task.FromResult(new LookupWriteResult(null, "INVALID_INPUT"));

        return repository.UpdateValueAsync(normalized, id, request with { DisplayName = name }, actorId, cancellationToken);
    }
}