using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NexaService.Api.Controllers;
using NexaService.Application.Features.Auth.Commands;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;
using NexaService.Infrastructure;
using NexaService.Infrastructure.Persistence.Auth;
using NexaService.Infrastructure.Persistence.Apps;

namespace NexaService.IntegrationTests;

public class LookupTests
{
    [Fact]
    public async Task Lookup_query_normalizes_category_code()
    {
        var repository = new FakeLookupRepository();
        var query = new LookupQuery(repository);

        var result = await query.GetActiveCategoryAsync(" application_category ", CancellationToken.None);

        Assert.Equal("APPLICATION_CATEGORY", repository.RequestedCode);
        Assert.Equal("APPLICATION_CATEGORY", result?.Code);
    }

    [Fact]
    public async Task Unknown_lookup_category_returns_not_found()
    {
        var controller = new AuthLookupsController(new LookupQuery(new FakeLookupRepository()));

        var result = await controller.GetCategory("unknown", CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public void Lookup_controller_requires_authentication()
    {
        Assert.NotEmpty(typeof(AuthLookupsController).GetCustomAttributes(typeof(AuthorizeAttribute), true));
    }

    [Theory]
    [InlineData("GetManagedCategory")]
    [InlineData("CreateValue")]
    [InlineData("UpdateValue")]
    public void Lookup_management_requires_platform_admin_policy(string method)
    {
        var attribute = (AuthorizeAttribute)Assert.Single(typeof(AuthLookupsController).GetMethod(method)!.GetCustomAttributes(typeof(AuthorizeAttribute), true));
        Assert.Equal("AppsAdminAccess", attribute.Policy);
    }

    [Fact]
    public async Task Lookup_management_rejects_invalid_input_before_persistence()
    {
        var repository = new FakeLookupRepository();
        var query = new LookupQuery(repository);
        var result = await query.CreateValueAsync("APPLICATION_CATEGORY", new CreateLookupValueRequest("invalid code", "Name", 0, true), "actor", CancellationToken.None);
        Assert.Equal("INVALID_INPUT", result.ErrorCode);
        Assert.False(repository.WriteCalled);
    }

    [LookupDatabaseFact]
    public async Task Lookup_repository_reads_active_values_from_postgres()
    {
        var configuration = new ConfigurationManager();
        configuration["Database:Auth:ConnectionString"] = Environment.GetEnvironmentVariable("NEXA_LOOKUP_TEST_DATABASE_URL");
        var connection = DependencyInjection.ResolveConnectionString(configuration, "Database:Auth:ConnectionString", "NEXA_LOOKUP_TEST_DATABASE_URL", "nexa_auth");
        var options = new DbContextOptionsBuilder<AuthDbContext>().UseNpgsql(connection).Options;
        await using var db = new AuthDbContext(options);
        var repository = new LookupRepository(db);

        foreach (var categoryCode in new[] { "APPLICATION_CATEGORY", "APPLICATION_TYPE", "INITIATIVE_TYPE", "APPLICATION_STATUS" })
        {
            var category = await repository.GetActiveCategoryAsync(categoryCode, CancellationToken.None);
            Assert.NotNull(category);
            Assert.NotEmpty(category.Values);
            Assert.All(category.Values, value => Assert.True(value.IsActive));
            Assert.Equal(category.Values.Select(value => value.SortOrder).Order(), category.Values.Select(value => value.SortOrder));
        }

        var statusCategory = await repository.GetActiveCategoryAsync("APPLICATION_STATUS", CancellationToken.None);
        Assert.NotNull(statusCategory);
        foreach (var requiredCode in new[] { "DRAFT", "ACTIVE", "PUBLISHED", "SUSPENDED", "DISABLED", "RETIRED", "ARCHIVED" })
        {
            Assert.Contains(statusCategory.Values, value => value.Code == requiredCode);
        }

        Assert.Null(await repository.GetActiveCategoryAsync("NONEXISTENT_LOOKUP_TEST", CancellationToken.None));
    }

    [LookupDatabaseFact]
    public async Task Application_user_list_uses_existing_database_columns()
    {
        var configuration = new ConfigurationManager();
        configuration["Database:Apps:ConnectionString"] = Environment.GetEnvironmentVariable("NEXA_LOOKUP_TEST_DATABASE_URL");
        var connection = DependencyInjection.ResolveConnectionString(configuration, "Database:Apps:ConnectionString", "NEXA_LOOKUP_TEST_DATABASE_URL", "nexa_app_manager");
        await using var db = new AppsDbContext(new DbContextOptionsBuilder<AppsDbContext>().UseNpgsql(connection).Options);
        var applicationId = await db.Applications.AsNoTracking().Select(item => item.Id).FirstAsync();

        var users = await new ApplicationReleaseRepository(db).ListUsersAsync(applicationId, CancellationToken.None);

        Assert.All(users, user => Assert.Equal(applicationId, user.ApplicationId));
    }

    [LookupDatabaseFact]
    public async Task Application_release_create_and_list_support_date_only_midnight_in_postgres()
    {
        var configuration = new ConfigurationManager();
        configuration["Database:Apps:ConnectionString"] = Environment.GetEnvironmentVariable("NEXA_LOOKUP_TEST_DATABASE_URL");
        var connection = DependencyInjection.ResolveConnectionString(configuration, "Database:Apps:ConnectionString", "NEXA_LOOKUP_TEST_DATABASE_URL", "nexa_app_manager");
        await using var db = new AppsDbContext(new DbContextOptionsBuilder<AppsDbContext>().UseNpgsql(connection).Options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            var applicationId = await db.Applications.AsNoTracking().Select(item => item.Id).FirstAsync();
            var repository = new ApplicationReleaseRepository(db);
            var version = $"99.{Random.Shared.Next(100, 999)}.{Random.Shared.Next(100, 999)}";
            var dateOnly = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Unspecified);

            var created = await repository.CreateAsync(
                applicationId,
                new NexaService.Application.Features.Apps.RegisterReleaseRequest(version, dateOnly, "Desc", "Notes"),
                "00000000-0000-4000-8000-000000000001",
                CancellationToken.None);

            Assert.Null(created.ErrorCode);
            Assert.NotNull(created.Release);
            Assert.Equal(new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc), created.Release.PlannedReleaseDate);

            var listed = await repository.ListAsync(applicationId, CancellationToken.None);
            Assert.Contains(listed, item => item.Version == version);
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }

    [LookupDatabaseFact]
    public async Task Lookup_repository_writes_and_audits_within_rolled_back_transaction()
    {
        var configuration = new ConfigurationManager();
        configuration["Database:Auth:ConnectionString"] = Environment.GetEnvironmentVariable("NEXA_LOOKUP_TEST_DATABASE_URL");
        var connection = DependencyInjection.ResolveConnectionString(configuration, "Database:Auth:ConnectionString", "NEXA_LOOKUP_TEST_DATABASE_URL", "nexa_auth");
        await using var db = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseNpgsql(connection).Options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            var actorId = await db.Users.Where(user => user.Status == "ACTIVE").Select(user => user.Id).FirstAsync();
            var repository = new LookupRepository(db);
            var code = $"TEST_{Guid.NewGuid():N}";
            var created = await repository.CreateValueAsync("APPLICATION_CATEGORY", new CreateLookupValueRequest(code, "Test value", 999, true), actorId, CancellationToken.None);
            Assert.NotNull(created.Value);
            var id = created.Value.Id;

            var updated = await repository.UpdateValueAsync("APPLICATION_CATEGORY", id, new UpdateLookupValueRequest("Edited value", 998, false), actorId, CancellationToken.None);
            Assert.NotNull(updated.Value);
            Assert.Equal("Edited value", updated.Value.DisplayName);
            Assert.False(updated.Value.IsActive);
            Assert.DoesNotContain((await repository.GetActiveCategoryAsync("APPLICATION_CATEGORY", CancellationToken.None))!.Values, value => value.Id == id);
            Assert.Contains((await repository.GetManagedCategoryAsync("APPLICATION_CATEGORY", CancellationToken.None))!.Values, value => value.Id == id && !value.IsActive);
            Assert.Equal(2, await db.AuditLogs.CountAsync(log => log.ResourceId == id.ToString() && log.EventType == "LOOKUP_MANAGEMENT"));

            var systemValue = await db.LookupValues.AsNoTracking().FirstAsync(value => value.IsSystem && value.IsActive);
            var category = await db.LookupCategories.AsNoTracking().SingleAsync(value => value.Id == systemValue.CategoryId);
            var protectedResult = await repository.UpdateValueAsync(category.Code, systemValue.Id, new UpdateLookupValueRequest(systemValue.DisplayName, systemValue.SortOrder, false), actorId, CancellationToken.None);
            Assert.Equal("PROTECTED", protectedResult.ErrorCode);
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }

    private sealed class FakeLookupRepository : ILookupRepository
    {
        public string? RequestedCode { get; private set; }
        public bool WriteCalled { get; private set; }

        public Task<LookupCategoryDto?> GetActiveCategoryAsync(string code, CancellationToken cancellationToken)
        {
            RequestedCode = code;
            return Task.FromResult(code == "APPLICATION_CATEGORY"
                ? new LookupCategoryDto(code, Array.Empty<LookupValueDto>())
                : null);
        }

        public Task<LookupCategoryDto?> GetManagedCategoryAsync(string code, CancellationToken cancellationToken)
            => GetActiveCategoryAsync(code, cancellationToken);

        public Task<LookupWriteResult> CreateValueAsync(string categoryCode, CreateLookupValueRequest request, string actorId, CancellationToken cancellationToken)
        {
            WriteCalled = true;
            return Task.FromResult(new LookupWriteResult(null, null));
        }

        public Task<LookupWriteResult> UpdateValueAsync(string categoryCode, Guid id, UpdateLookupValueRequest request, string actorId, CancellationToken cancellationToken)
        {
            WriteCalled = true;
            return Task.FromResult(new LookupWriteResult(null, null));
        }
    }
}

public sealed class LookupDatabaseFactAttribute : FactAttribute
{
    public LookupDatabaseFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("NEXA_LOOKUP_TEST_DATABASE_URL")))
            Skip = "Set NEXA_LOOKUP_TEST_DATABASE_URL to run read-only PostgreSQL lookup verification.";
    }
}