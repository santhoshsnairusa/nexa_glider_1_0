using NexaService.Application.Features.Auth.DTOs;

namespace NexaService.Application.Features.Auth.Interfaces;

public interface IAuditService
{
    Task WriteAsync(AuditWriteRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<AuditEntryDto>> SearchAsync(AuditSearchRequest request, CancellationToken cancellationToken = default);
}
