using System.Text.Json;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Application.Features.Auth.Commands;

public sealed class AuditCommand
{
    private readonly IAuditService auditService;

    public AuditCommand(IAuditService auditService)
    {
        this.auditService = auditService;
    }

    public Task WriteAsync(AuditWriteRequest request, CancellationToken cancellationToken = default)
    {
        var sanitized = request with
        {
            EventType = Sanitize(request.EventType, 128),
            Action = Sanitize(request.Action, 128),
            IpAddress = Sanitize(request.IpAddress, 64),
            UserAgent = Sanitize(request.UserAgent, 512),
            CorrelationId = Sanitize(request.CorrelationId, 128),
            Metadata = SanitizeMetadata(request.Metadata)
        };
        return auditService.WriteAsync(sanitized, cancellationToken);
    }

    public Task<IReadOnlyCollection<AuditEntryDto>> SearchAsync(AuditSearchRequest request, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        return auditService.SearchAsync(request with { Page = page, PageSize = pageSize }, cancellationToken);
    }

    private static string Sanitize(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var normalized = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return normalized.Length <= maxLength ? normalized : normalized[..maxLength];
    }

    private static IReadOnlyDictionary<string, string?> SanitizeMetadata(IReadOnlyDictionary<string, string?>? metadata)
    {
        if (metadata is null) return new Dictionary<string, string?>();
        var result = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var pair in metadata.Where(pair => pair.Key.Length <= 128).Take(50))
        {
            var key = pair.Key.Replace('\r', ' ').Replace('\n', ' ').Trim();
            var keyLower = key.ToLowerInvariant();
            if (keyLower.Contains("password") || keyLower.Contains("token") || keyLower.Contains("secret") ||
                keyLower.Contains("cookie") || keyLower.Contains("authorization"))
            {
                continue;
            }
            var value = pair.Value is null ? null : Sanitize(pair.Value, 2048);
            if (key.Length > 0) result[key] = value;
        }
        return result;
    }
}
