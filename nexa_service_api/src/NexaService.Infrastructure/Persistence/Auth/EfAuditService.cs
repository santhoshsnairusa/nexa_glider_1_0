using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class EfAuditService : IAuditService
{
    private readonly AuthDbContext db;

    public EfAuditService(AuthDbContext db)
    {
        this.db = db;
    }

    public async Task WriteAsync(AuditWriteRequest request, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var correlationId = string.IsNullOrWhiteSpace(request.CorrelationId)
            ? Guid.NewGuid().ToString("N")
            : request.CorrelationId;
        var metadata = request.Metadata is null
            ? new Dictionary<string, string?>
            {
                ["outcome"] = request.Outcome,
                ["tenantId"] = request.TenantId,
                ["correlationId"] = correlationId,
                ["at"] = now.ToString("O")
            }
            : new Dictionary<string, string?>(request.Metadata, StringComparer.Ordinal)
            {
                ["outcome"] = request.Outcome,
                ["tenantId"] = request.TenantId,
                ["correlationId"] = correlationId,
                ["at"] = now.ToString("O")
            };

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(),
            UserId = request.UserId,
            ActorUserId = request.ActorUserId,
            ApplicationId = request.ApplicationId,
            EventType = request.EventType,
            Action = request.Action,
            ResourceType = request.ResourceType,
            ResourceId = request.ResourceId,
            IpAddress = request.IpAddress,
            UserAgent = request.UserAgent,
            Metadata = JsonSerializer.Serialize(metadata),
            CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<AuditEntryDto>> SearchAsync(AuditSearchRequest request, CancellationToken cancellationToken = default)
    {
        var query = db.AuditLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.UserId))
            query = query.Where(value => value.UserId == request.UserId);
        if (!string.IsNullOrWhiteSpace(request.ActorUserId))
            query = query.Where(value => value.ActorUserId == request.ActorUserId);
        if (!string.IsNullOrWhiteSpace(request.ApplicationId))
            query = query.Where(value => value.ApplicationId == request.ApplicationId);
        if (!string.IsNullOrWhiteSpace(request.EventType))
            query = query.Where(value => value.EventType == request.EventType);
        if (!string.IsNullOrWhiteSpace(request.TenantId))
            query = query.Where(value => value.Metadata != null && value.Metadata.Contains("\"tenantId\":\"" + request.TenantId + "\""));
        if (!string.IsNullOrWhiteSpace(request.Outcome))
            query = query.Where(value => value.Metadata != null && value.Metadata.Contains("\"outcome\":\"" + request.Outcome + "\""));
        if (request.FromUtc.HasValue)
            query = query.Where(value => value.CreatedAt >= request.FromUtc.Value);
        if (request.ToUtc.HasValue)
            query = query.Where(value => value.CreatedAt <= request.ToUtc.Value);

        var rows = await query
            .OrderByDescending(value => value.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return rows.Select(value =>
        {
            string? correlationId = null;
            string? tenantId = null;
            string? outcome = null;
            if (!string.IsNullOrWhiteSpace(value.Metadata))
            {
                try
                {
                    using var document = JsonDocument.Parse(value.Metadata);
                    if (document.RootElement.TryGetProperty("correlationId", out var correlation)) correlationId = correlation.GetString();
                    if (document.RootElement.TryGetProperty("tenantId", out var tenant)) tenantId = tenant.GetString();
                    if (document.RootElement.TryGetProperty("outcome", out var outcomeElement)) outcome = outcomeElement.GetString();
                }
                catch (JsonException)
                {
                }
            }

            return new AuditEntryDto(
                value.Id,
                value.UserId,
                value.ActorUserId,
                value.ApplicationId,
                value.EventType,
                value.Action,
                value.ResourceType,
                value.ResourceId,
                value.IpAddress,
                value.UserAgent,
                value.Metadata,
                value.CreatedAt,
                correlationId ?? string.Empty);
        }).ToList();
    }
}
