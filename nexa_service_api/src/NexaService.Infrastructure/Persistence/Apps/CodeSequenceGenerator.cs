using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class CodeSequenceGenerator : ICodeSequenceGenerator
{
    private readonly AppsDbContext db;

    public CodeSequenceGenerator(AppsDbContext db)
    {
        this.db = db;
    }

    public async Task<int> AllocateNextAsync(
        string scopeKey,
        string typeKey,
        int minExistingValue,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(scopeKey))
            throw new ArgumentException("Scope key is required.", nameof(scopeKey));
        if (string.IsNullOrWhiteSpace(typeKey))
            throw new ArgumentException("Type key is required.", nameof(typeKey));

        var floor = Math.Max(0, minExistingValue);
        var initialValue = floor + 1;
        var now = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);

        await db.Database.OpenConnectionAsync(cancellationToken);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = """
            INSERT INTO "nexa_app_manager"."ApplicationCodeSequence"
              ("companyCode", "typeCode", "lastValue", "updatedAt")
            VALUES (@scopeKey, @typeKey, @initialValue, @updatedAt)
            ON CONFLICT ("companyCode", "typeCode")
            DO UPDATE SET
              "lastValue" = GREATEST("ApplicationCodeSequence"."lastValue", @minExistingValue) + 1,
              "updatedAt" = EXCLUDED."updatedAt"
            RETURNING "lastValue"
            """;

        var scopeParameter = command.CreateParameter();
        scopeParameter.ParameterName = "scopeKey";
        scopeParameter.Value = scopeKey.Trim();

        var typeParameter = command.CreateParameter();
        typeParameter.ParameterName = "typeKey";
        typeParameter.Value = typeKey.Trim();

        var initialParameter = command.CreateParameter();
        initialParameter.ParameterName = "initialValue";
        initialParameter.Value = initialValue;

        var minParameter = command.CreateParameter();
        minParameter.ParameterName = "minExistingValue";
        minParameter.Value = floor;

        var updatedParameter = command.CreateParameter();
        updatedParameter.ParameterName = "updatedAt";
        updatedParameter.Value = now;

        command.Parameters.Add(scopeParameter);
        command.Parameters.Add(typeParameter);
        command.Parameters.Add(initialParameter);
        command.Parameters.Add(minParameter);
        command.Parameters.Add(updatedParameter);

        var value = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(value, CultureInfo.InvariantCulture);
    }
}
