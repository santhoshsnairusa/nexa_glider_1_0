using NexaService.Application.Features.Auth.DTOs;

namespace NexaService.Application.Features.Auth.Interfaces;

public interface ILookupRepository
{
    Task<LookupCategoryDto?> GetActiveCategoryAsync(string code, CancellationToken cancellationToken);
    Task<LookupCategoryDto?> GetManagedCategoryAsync(string code, CancellationToken cancellationToken);
    Task<LookupWriteResult> CreateValueAsync(string categoryCode, CreateLookupValueRequest request, string actorId, CancellationToken cancellationToken);
    Task<LookupWriteResult> UpdateValueAsync(string categoryCode, Guid id, UpdateLookupValueRequest request, string actorId, CancellationToken cancellationToken);
}