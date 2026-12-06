using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class SalesRequestRepository : ISalesRequestRepository
{
    private static readonly string[] OpenStatuses = ["NEW", "IN_REVIEW", "NEEDS_INFORMATION", "QUALIFIED"];
    private readonly AppsDbContext db;
    private readonly ICodeSequenceGenerator codeSequences;

    public SalesRequestRepository(AppsDbContext db, ICodeSequenceGenerator codeSequences)
    {
        this.db = db;
        this.codeSequences = codeSequences;
    }

    private static DateTime UtcNowUnspecified() => DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);

    private static DateTime ToUtcUnspecified(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value;
        return DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
    }

    public async Task<SalesRequestDto?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken)
    {
        var row = await db.SalesRequests.AsNoTracking()
            .FirstOrDefaultAsync(r => r.IdempotencyKey == idempotencyKey, cancellationToken);
        return row is null ? null : ToDto(row);
    }

    public async Task<SalesRequestDto?> FindOpenDuplicateAsync(
        string normalizedEmail,
        string applicationId,
        string packageId,
        string billingCycle,
        CancellationToken cancellationToken)
    {
        var row = await db.SalesRequests.AsNoTracking()
            .Where(r =>
                r.ContactEmail.ToLower() == normalizedEmail &&
                r.ApplicationId == applicationId &&
                r.PackageId == packageId &&
                r.BillingCycle == billingCycle &&
                OpenStatuses.Contains(r.Status))
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? null : ToDto(row);
    }

    public async Task<string?> FindSuggestedSubscriberIdByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        return await db.Subscribers.AsNoTracking()
            .Where(s => s.ContactEmail.ToLower() == normalizedEmail)
            .OrderByDescending(s => s.UpdatedAt)
            .Select(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<SalesRequestDto> CreateAsync(
        CreateSalesRequestPersistenceRecord record,
        string actorId,
        CancellationToken cancellationToken)
    {
        var now = UtcNowUnspecified();
        var year = DateTime.UtcNow.Year.ToString(CultureInfo.InvariantCulture);
        var seq = await codeSequences.AllocateNextAsync("SRQ", year, 0, cancellationToken);
        var requestNumber = $"SRQ-{year}-{seq:D4}";

        var appCode = await db.Applications.AsNoTracking()
            .Where(a => a.Id == record.ApplicationId)
            .Select(a => a.Code)
            .FirstOrDefaultAsync(cancellationToken) ?? record.ApplicationCode;

        var entity = new SalesRequest
        {
            Id = Guid.NewGuid().ToString(),
            RequestNumber = requestNumber,
            IdempotencyKey = record.IdempotencyKey,
            ApplicationId = record.ApplicationId,
            ApplicationCode = appCode,
            ApplicationName = record.ApplicationName,
            PackageId = record.PackageId,
            PackageCode = record.PackageCode,
            PackageName = record.PackageName,
            BillingCycle = record.BillingCycle,
            PricingModel = record.PricingModel,
            RequestedSeats = record.RequestedSeats,
            QuotedPrice = record.QuotedPrice,
            Currency = record.Currency,
            CustomerMode = record.CustomerMode,
            AccountType = record.AccountType,
            BusinessName = record.BusinessName,
            ContactName = record.ContactName,
            ContactEmail = record.ContactEmail,
            ContactPhone = record.ContactPhone,
            ContactDetails = record.ContactDetails,
            Notes = record.Notes,
            Source = record.Source,
            CustomerRelationship = record.CustomerRelationship,
            VerifiedUserId = record.VerifiedUserId,
            VerifiedSubscriberId = record.VerifiedSubscriberId,
            VerifiedTenantId = record.VerifiedTenantId,
            SuggestedSubscriberId = record.SuggestedSubscriberId,
            SuggestedTenantId = record.SuggestedTenantId,
            Status = "NEW",
            CreatedAt = now,
            UpdatedAt = now
        };

        db.SalesRequests.Add(entity);
        AddAudit(entity, "SUBMITTED", null, "NEW", actorId,
            $"Public sales request {requestNumber} submitted ({record.AccountType}, {record.BillingCycle}, {record.RequestedSeats} seat(s)).",
            now);

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<SalesRequestPagedResultDto> ListAsync(SalesRequestListQuery query, CancellationToken cancellationToken)
    {
        var q = db.SalesRequests.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Status))
            q = q.Where(r => r.Status == query.Status.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(query.Relationship))
            q = q.Where(r => r.CustomerRelationship == query.Relationship.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(query.AccountType))
            q = q.Where(r => r.AccountType == query.AccountType.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(query.ApplicationId))
            q = q.Where(r => r.ApplicationId == query.ApplicationId.Trim());
        if (!string.IsNullOrWhiteSpace(query.AssignedToUserId))
            q = q.Where(r => r.AssignedToUserId == query.AssignedToUserId.Trim());
        if (!string.IsNullOrWhiteSpace(query.Source))
            q = q.Where(r => r.Source == query.Source.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(r =>
                r.RequestNumber.ToLower().Contains(term) ||
                r.ContactEmail.ToLower().Contains(term) ||
                (r.BusinessName != null && r.BusinessName.ToLower().Contains(term)) ||
                (r.ContactName != null && r.ContactName.ToLower().Contains(term)) ||
                r.ApplicationName.ToLower().Contains(term) ||
                r.PackageName.ToLower().Contains(term));
        }

        var totalCount = await q.CountAsync(cancellationToken);
        var items = await q
            .OrderByDescending(r => r.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)query.PageSize);
        return new SalesRequestPagedResultDto(
            items.Select(ToDto).ToArray(),
            query.Page,
            query.PageSize,
            totalCount,
            totalPages);
    }

    public async Task<SalesRequestDto?> GetByIdAsync(string id, CancellationToken cancellationToken)
    {
        var row = await db.SalesRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        return row is null ? null : ToDto(row);
    }

    public async Task<IReadOnlyCollection<ApprovalHistoryDto>> ListAuditHistoryAsync(string requestId, CancellationToken cancellationToken)
    {
        var rows = await db.ApprovalHistories.AsNoTracking()
            .Where(h => h.EntityType == "SALES_REQUEST" && h.EntityId == requestId)
            .OrderByDescending(h => h.CreatedAt)
            .ToListAsync(cancellationToken);

        return rows.Select(h => new ApprovalHistoryDto(
            h.Id,
            h.EntityType,
            h.EntityId,
            h.TenantId,
            h.ApplicationId,
            h.Action,
            h.PreviousStatus,
            h.NewStatus,
            h.ActorUserId,
            null,
            h.Comments,
            h.CreatedAt)).ToArray();
    }

    public async Task<SalesRequestDto?> AssignAsync(string id, string? assignedToUserId, string actorId, CancellationToken cancellationToken)
    {
        var entity = await db.SalesRequests.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return null;

        var now = UtcNowUnspecified();
        var previousStatus = entity.Status;
        entity.AssignedToUserId = assignedToUserId;
        if (entity.Status == "NEW" && !string.IsNullOrWhiteSpace(assignedToUserId))
            entity.Status = "IN_REVIEW";
        entity.UpdatedAt = now;

        AddAudit(entity, "ASSIGNED", previousStatus, entity.Status, actorId,
            string.IsNullOrWhiteSpace(assignedToUserId) ? "Unassigned request." : $"Assigned to user {assignedToUserId}.",
            now);

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<SalesRequestDto?> AddNoteAsync(string id, string note, string actorId, CancellationToken cancellationToken)
    {
        var entity = await db.SalesRequests.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return null;

        var now = UtcNowUnspecified();
        var stamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        entity.InternalNotes = string.IsNullOrWhiteSpace(entity.InternalNotes)
            ? $"[{stamp} UTC] {note}"
            : $"{entity.InternalNotes}\n[{stamp} UTC] {note}";
        entity.UpdatedAt = now;

        AddAudit(entity, "NOTE_ADDED", entity.Status, entity.Status, actorId, note, now);

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<SalesRequestDto?> RecordContactAsync(
        string id,
        DateTime lastContactedAt,
        DateTime? nextFollowUpAt,
        string? summary,
        string actorId,
        CancellationToken cancellationToken)
    {
        var entity = await db.SalesRequests.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return null;

        var now = UtcNowUnspecified();
        entity.LastContactedAt = ToUtcUnspecified(lastContactedAt);
        entity.NextFollowUpAt = nextFollowUpAt.HasValue
            ? ToUtcUnspecified(nextFollowUpAt.Value)
            : entity.NextFollowUpAt;
        entity.UpdatedAt = now;

        var comment = string.IsNullOrWhiteSpace(summary)
            ? $"Contact logged ({lastContactedAt:yyyy-MM-dd HH:mm} UTC)."
            : $"Contact logged: {summary}";
        AddAudit(entity, "CONTACT_LOGGED", entity.Status, entity.Status, actorId, comment, now);

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<SalesRequestDto?> UpdateStatusAsync(
        string id,
        string targetStatus,
        string? rejectionReason,
        string? comments,
        string actorId,
        CancellationToken cancellationToken)
    {
        var entity = await db.SalesRequests.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return null;

        var now = UtcNowUnspecified();
        var previousStatus = entity.Status;
        entity.Status = targetStatus;
        if (targetStatus == "REJECTED")
            entity.RejectionReason = rejectionReason;
        entity.UpdatedAt = now;

        var auditComment = targetStatus == "REJECTED"
            ? $"Rejected: {rejectionReason}{(string.IsNullOrWhiteSpace(comments) ? string.Empty : $" — {comments}")}"
            : comments ?? $"Status updated to {targetStatus}.";

        AddAudit(entity, "STATUS_CHANGED", previousStatus, targetStatus, actorId, auditComment, now);

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<SalesRequestDto?> LinkCustomerAsync(
        string id,
        string? subscriberId,
        string? tenantId,
        string? accessRequestId,
        string relationship,
        string? comments,
        string actorId,
        CancellationToken cancellationToken)
    {
        var entity = await db.SalesRequests.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return null;

        var now = UtcNowUnspecified();
        entity.VerifiedSubscriberId = subscriberId ?? entity.VerifiedSubscriberId;
        entity.VerifiedTenantId = tenantId ?? entity.VerifiedTenantId;
        entity.ConvertedSubscriberId = subscriberId ?? entity.ConvertedSubscriberId;
        entity.ConvertedTenantId = tenantId ?? entity.ConvertedTenantId;
        entity.ConvertedAccessRequestId = accessRequestId ?? entity.ConvertedAccessRequestId;
        entity.CustomerRelationship = relationship;
        entity.UpdatedAt = now;

        AddAudit(entity, "CUSTOMER_LINKED", entity.Status, entity.Status, actorId,
            comments ?? $"Linked customer (Subscriber={entity.VerifiedSubscriberId ?? "-"}, Tenant={entity.VerifiedTenantId ?? "-"}).",
            now);

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<SalesRequestDto?> MarkConvertedAsync(
        string id,
        string? subscriberId,
        string? tenantId,
        string? accessRequestId,
        string? comments,
        string actorId,
        CancellationToken cancellationToken)
    {
        var entity = await db.SalesRequests.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return null;

        var now = UtcNowUnspecified();
        var previousStatus = entity.Status;
        entity.Status = "CONVERTED";
        entity.ConvertedSubscriberId = subscriberId ?? entity.ConvertedSubscriberId;
        entity.ConvertedTenantId = tenantId ?? entity.ConvertedTenantId;
        entity.ConvertedAccessRequestId = accessRequestId ?? entity.ConvertedAccessRequestId;
        entity.CustomerRelationship = "EXISTING_CUSTOMER";
        entity.UpdatedAt = now;

        AddAudit(entity, "CONVERTED", previousStatus, "CONVERTED", actorId,
            comments ?? $"Converted with Subscriber={entity.ConvertedSubscriberId ?? "-"}, Tenant={entity.ConvertedTenantId ?? "-"}.",
            now);

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    private void AddAudit(
        SalesRequest entity,
        string action,
        string? previousStatus,
        string newStatus,
        string actorId,
        string? comments,
        DateTime _)
    {
        // approval_history is mapped with Npgsql default timestamptz parameter kind (UTC)
        // in AppsDbContext, matching SubscriberOnboardingRepository.
        db.ApprovalHistories.Add(new ApprovalHistory
        {
            Id = Guid.NewGuid(),
            EntityType = "SALES_REQUEST",
            EntityId = entity.Id,
            TenantId = entity.VerifiedTenantId ?? entity.ConvertedTenantId,
            ApplicationId = entity.ApplicationId,
            Action = action,
            PreviousStatus = previousStatus,
            NewStatus = newStatus,
            ActorUserId = actorId,
            Comments = comments,
            CreatedAt = DateTime.UtcNow
        });
    }

    private static SalesRequestDto ToDto(SalesRequest r) => new(
        r.Id,
        r.RequestNumber,
        r.ApplicationId,
        r.ApplicationCode,
        r.ApplicationName,
        r.PackageId,
        r.PackageCode,
        r.PackageName,
        r.BillingCycle,
        r.PricingModel,
        r.RequestedSeats,
        r.QuotedPrice,
        r.Currency,
        r.CustomerMode,
        r.AccountType,
        r.BusinessName,
        r.ContactName,
        r.ContactEmail,
        r.ContactPhone,
        r.ContactDetails,
        r.Notes,
        r.Source,
        r.CustomerRelationship,
        r.VerifiedUserId,
        null,
        r.VerifiedSubscriberId,
        r.VerifiedTenantId,
        null,
        r.SuggestedSubscriberId,
        r.SuggestedTenantId,
        r.Status,
        r.AssignedToUserId,
        null,
        r.InternalNotes,
        r.LastContactedAt,
        r.NextFollowUpAt,
        r.RejectionReason,
        r.ConvertedSubscriberId,
        r.ConvertedTenantId,
        r.ConvertedAccessRequestId,
        r.CreatedAt,
        r.UpdatedAt);
}
