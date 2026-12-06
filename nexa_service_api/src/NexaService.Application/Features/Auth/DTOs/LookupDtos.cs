namespace NexaService.Application.Features.Auth.DTOs;

public sealed record LookupValueDto(Guid Id, string Code, string DisplayName, int SortOrder, bool IsActive, bool IsSystem = false);

public sealed record LookupCategoryDto(string Code, IReadOnlyCollection<LookupValueDto> Values);

public sealed record CreateLookupValueRequest(string Code, string DisplayName, int SortOrder, bool IsActive);

public sealed record UpdateLookupValueRequest(string DisplayName, int SortOrder, bool IsActive);

public sealed record LookupWriteResult(LookupValueDto? Value, string? ErrorCode);