using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class ApplicationRegistrationRepository : IApplicationRegistrationRepository
{
    private readonly AppsDbContext db;
    private readonly ICodeSequenceGenerator sequenceGenerator;

    public ApplicationRegistrationRepository(AppsDbContext db, ICodeSequenceGenerator sequenceGenerator)
    {
        this.db = db;
        this.sequenceGenerator = sequenceGenerator;
    }

    public async Task<ApplicationRegistrationResult> RegisterAsync(
        RegisterApplicationRequest request,
        string creatorId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var typeCode = string.IsNullOrWhiteSpace(request.Type)
            ? "PROJECT"
            : request.Type.Trim().ToUpperInvariant();

        var appType = await db.ApplicationTypes
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.Code == typeCode && value.IsActive, cancellationToken);

        if (appType is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "INVALID_APPLICATION_TYPE");
        }

        var companyCode = (Environment.GetEnvironmentVariable("APP_COMPANY_CODE") ?? "NEX").Trim().ToUpperInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(companyCode, "^[A-Z0-9]{2,5}$"))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "INVALID_COMPANY_CODE");
        }

        string code;
        for (var attempt = 0; attempt < 25; attempt++)
        {
            var sequenceValue = await sequenceGenerator.AllocateNextAsync(companyCode, appType.Code, 0, cancellationToken);
            code = $"{companyCode}-{appType.ShortCode}-{sequenceValue.ToString("D5", System.Globalization.CultureInfo.InvariantCulture)}";

            var inserted = await InsertApplicationAsync(request, creatorId, appType.Code, code, cancellationToken);
            if (inserted.Inserted)
            {
                await InsertAuditAsync(creatorId, request.OwnerId!, inserted.Application!.Id, code, inserted.Application.Status, cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return new(inserted.Application, null);
            }
        }

        await transaction.RollbackAsync(cancellationToken);
        return new(null, "DUPLICATE_APPLICATION");
    }

    private async Task<ApplicationInsertResult> InsertApplicationAsync(
        RegisterApplicationRequest request,
        string creatorId,
        string typeCode,
        string code,
        CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid().ToString();
        var clientId = Guid.NewGuid().ToString();
        var now = DateTime.UtcNow;
        var status = string.IsNullOrWhiteSpace(request.Status)
            ? "DRAFT"
            : request.Status.Trim().ToUpperInvariant();

        var affectedRows = await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "nexa_app_manager"."Application"
              ("id", "code", "name", "description", "url", "logo", "status", "clientId",
               "ownerId", "createdBy", "updatedBy", "createdAt", "updatedAt", "type",
               "applicationCategoryId", "applicationTypeId", "initiativeTypeId",
               "publicationStatus", "isPubliclyVisible", "allowSelfSubscribe")
            VALUES
              ({0}, {1}, {2}, {3}, NULLIF({4}, ''), NULLIF({5}, ''), {6}, {7}, {8}, {9}, {10}, {11}, {12}, {13},
               NULLIF({14}, ''), NULLIF({15}, ''), NULLIF({16}, ''), 'DRAFT', false, true)
            ON CONFLICT ("code") DO NOTHING
            """,
            new object[]
            {
                id, code, request.Name.Trim(), request.Description is null ? null : request.Description.Trim(),
                request.Url?.Trim() ?? string.Empty, request.Logo?.Trim() ?? string.Empty,
                status, clientId, request.OwnerId!, creatorId, creatorId, now, now, typeCode,
                request.ApplicationCategoryId ?? string.Empty, request.ApplicationTypeId ?? string.Empty, request.InitiativeTypeId ?? string.Empty
            }, cancellationToken);

        if (affectedRows == 0)
        {
            return new ApplicationInsertResult(false, null);
        }

        return new ApplicationInsertResult(true, new RegisteredApplicationDto(
            id, code, request.Name.Trim(), request.Description?.Trim(),
            string.IsNullOrWhiteSpace(request.Url) ? null : request.Url.Trim(),
            string.IsNullOrWhiteSpace(request.Logo) ? null : request.Logo.Trim(),
            status, clientId, request.OwnerId!, typeCode, creatorId, creatorId, now, now,
            request.ApplicationCategoryId, request.ApplicationTypeId, request.InitiativeTypeId));
    }

    private sealed record ApplicationInsertResult(bool Inserted, RegisteredApplicationDto? Application);

    private async Task InsertAuditAsync(
        string actorId,
        string ownerId,
        string applicationId,
        string applicationCode,
        string status,
        CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var details = JsonSerializer.SerializeToElement(new
        {
            ownerId,
            applicationCode,
            status,
            action = "APPLICATION_REGISTERED"
        });

        await db.Database.OpenConnectionAsync(cancellationToken);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = """
            INSERT INTO "nexa_app_manager"."catalog_audit_logs"
              ("id", "actorId", "tenantId", "action", "entityType", "entityId", "details", "createdAt")
            VALUES (@id, @actorId, NULL, 'REGISTER', 'APPLICATION', @entityId, CAST(@details AS jsonb), @createdAt)
            """;

        var idParameter = command.CreateParameter(); idParameter.ParameterName = "id"; idParameter.Value = id; idParameter.DbType = System.Data.DbType.Guid;
        var actorParameter = command.CreateParameter(); actorParameter.ParameterName = "actorId"; actorParameter.Value = actorId;
        var entityParameter = command.CreateParameter(); entityParameter.ParameterName = "entityId"; entityParameter.Value = applicationId;
        var detailsParameter = command.CreateParameter(); detailsParameter.ParameterName = "details"; detailsParameter.Value = details.ToString(); detailsParameter.DbType = System.Data.DbType.String;
        var createdParameter = command.CreateParameter(); createdParameter.ParameterName = "createdAt"; createdParameter.Value = now;

        command.Parameters.Add(idParameter);
        command.Parameters.Add(actorParameter);
        command.Parameters.Add(entityParameter);
        command.Parameters.Add(detailsParameter);
        command.Parameters.Add(createdParameter);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
