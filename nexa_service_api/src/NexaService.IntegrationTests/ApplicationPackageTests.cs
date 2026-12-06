using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NexaService.Api.Controllers;
using NexaService.Application.Features.Apps;
using NexaService.Application.Features.Auth.Commands;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;
using NexaService.Infrastructure;
using NexaService.Infrastructure.Persistence.Apps;
using NexaService.Infrastructure.Persistence.Auth;

namespace NexaService.IntegrationTests;

public class ApplicationPackageTests
{
    [Theory]
    [InlineData("AUTH", "BASIC", 1, "PKG_AUTH_BSC_0001")]
    [InlineData("auth", "basic", 2, "PKG_AUTH_BSC_0002")]
    [InlineData("AUTH", "ADVANCED", 3, "PKG_AUTH_ADV_0003")]
    [InlineData("AUTH", "PREMIUM", 4, "PKG_AUTH_PRM_0004")]
    [InlineData("AUTH", "ENTERPRISE", 5, "PKG_AUTH_ENT_0005")]
    [InlineData("AUTH", "CUSTOM", 6, "PKG_AUTH_CST_0006")]
    [InlineData("NEX-PRJ-00001", "BASIC", 12, "PKG_NEX-PRJ-00001_BSC_0012")]
    public void Package_code_generator_formats_expected_codes(string appCode, string packageType, int sequence, string expected)
    {
        Assert.Equal(expected, PackageCodeGenerator.FormatCode(appCode, packageType, sequence));
    }

    [Fact]
    public void Packages_controller_requires_apps_admin_policy()
    {
        var attribute = (AuthorizeAttribute)Assert.Single(
            typeof(PackagesController).GetCustomAttributes(typeof(AuthorizeAttribute), true));
        Assert.Equal("AppsAdminAccess", attribute.Policy);
    }

    [Fact]
    public async Task Package_command_generates_codes_per_app_and_type_using_lookup_and_enforces_immutability()
    {
        var lookupQuery = new LookupQuery(new FakePackageTierLookupRepository());
        var repository = new InMemoryApplicationPackageRepository(new Dictionary<string, string>
        {
            ["app-auth"] = "AUTH",
            ["app-bill"] = "BILL"
        });
        var command = new ApplicationPackageCommand(repository, lookupQuery);

        var invalidType = await command.CreateAsync(
            new CreateApplicationPackageRequest("app-auth", "CLIENT_OVERRIDE", "Invalid", "UNKNOWN_TIER", null, null, 1, false, 1, 10, 0, "ACTIVE", "DRAFT", 10m, 100m, "USD", "MONTHLY", "FLAT_RATE"),
            "actor-1",
            CancellationToken.None);
        Assert.Equal("INVALID_PACKAGE_TYPE", invalidType.ErrorCode);

        var firstBasic = await command.CreateAsync(
            new CreateApplicationPackageRequest("app-auth", "CLIENT_SHOULD_BE_IGNORED", "Basic Starter", "BASIC", null, null, 1, false, 1, 10, 0, "ACTIVE", "DRAFT", 10m, 100m, "USD", "MONTHLY", "FLAT_RATE"),
            "actor-1",
            CancellationToken.None);
        Assert.Null(firstBasic.ErrorCode);
        Assert.Equal("PKG_AUTH_BSC_0001", firstBasic.Package!.PackageCode);

        var secondBasic = await command.CreateAsync(
            new CreateApplicationPackageRequest("app-auth", null, "Basic Plus", "BASIC", null, null, 2, false, 1, 20, 0, "ACTIVE", "DRAFT", 20m, 200m, "USD", "MONTHLY", "FLAT_RATE"),
            "actor-1",
            CancellationToken.None);
        Assert.Equal("PKG_AUTH_BSC_0002", secondBasic.Package!.PackageCode);

        var firstAdvanced = await command.CreateAsync(
            new CreateApplicationPackageRequest("app-auth", null, "Advanced Plan", "ADVANCED", null, null, 3, false, 1, 50, 0, "ACTIVE", "DRAFT", 50m, 500m, "USD", "MONTHLY", "FLAT_RATE"),
            "actor-1",
            CancellationToken.None);
        Assert.Equal("PKG_AUTH_ADV_0001", firstAdvanced.Package!.PackageCode);

        var otherAppBasic = await command.CreateAsync(
            new CreateApplicationPackageRequest("app-bill", null, "Billing Basic", "BASIC", null, null, 1, false, 1, 10, 0, "ACTIVE", "DRAFT", 15m, 150m, "USD", "MONTHLY", "FLAT_RATE"),
            "actor-1",
            CancellationToken.None);
        Assert.Equal("PKG_BILL_BSC_0001", otherAppBasic.Package!.PackageCode);

        // Attempting to change generated package code is rejected
        var immutableAttempt = await command.UpdateAsync(
            firstBasic.Package.Id,
            new UpdateApplicationPackageRequest("PKG_AUTH_BSC_9999", "Renamed", null, null, null, null, null, null, null, null, null, null, null, null, null, null, null),
            "actor-1",
            CancellationToken.None);
        Assert.Equal("PACKAGE_CODE_IMMUTABLE", immutableAttempt.ErrorCode);

        // Updating other fields preserves the generated code
        var updated = await command.UpdateAsync(
            firstBasic.Package.Id,
            new UpdateApplicationPackageRequest(null, "Basic Starter Renamed", "ADVANCED", null, null, null, null, null, null, null, null, null, 19m, null, null, null, null),
            "actor-1",
            CancellationToken.None);
        Assert.Null(updated.ErrorCode);
        Assert.Equal("PKG_AUTH_BSC_0001", updated.Package!.PackageCode);
        Assert.Equal("Basic Starter Renamed", updated.Package.PackageName);
    }

    [LookupDatabaseFact]
    public async Task Package_repository_generates_unique_codes_per_app_and_type_and_preserves_existing_codes_in_postgres()
    {
        var configuration = new ConfigurationManager();
        var rawUrl = Environment.GetEnvironmentVariable("NEXA_LOOKUP_TEST_DATABASE_URL");
        configuration["Database:Auth:ConnectionString"] = rawUrl;
        configuration["Database:Apps:ConnectionString"] = rawUrl;

        var authConn = DependencyInjection.ResolveConnectionString(configuration, "Database:Auth:ConnectionString", "NEXA_LOOKUP_TEST_DATABASE_URL", "nexa_auth");
        var appsConn = DependencyInjection.ResolveConnectionString(configuration, "Database:Apps:ConnectionString", "NEXA_LOOKUP_TEST_DATABASE_URL", "nexa_app_manager");

        await using var authDb = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseNpgsql(authConn).Options);
        await using var appsDb = new AppsDbContext(new DbContextOptionsBuilder<AppsDbContext>().UseNpgsql(appsConn).Options);
        await using var transaction = await appsDb.Database.BeginTransactionAsync();
        try
        {
            var lookupQuery = new LookupQuery(new LookupRepository(authDb));
            var sequenceGenerator = new CodeSequenceGenerator(appsDb);
            var repository = new ApplicationPackageRepository(appsDb, sequenceGenerator);
            var command = new ApplicationPackageCommand(repository, lookupQuery);

            var app = await appsDb.Applications.AsNoTracking()
                .Select(item => new { item.Id, item.Code })
                .FirstAsync();
            var existingPackages = await repository.ListByApplicationAsync(app.Id, CancellationToken.None);
            var expectedBasicPrefix = PackageCodeGenerator.BuildPrefix(app.Code, "BASIC");
            var expectedAdvPrefix = PackageCodeGenerator.BuildPrefix(app.Code, "ADVANCED");

            var firstBasic = await command.CreateAsync(
                new CreateApplicationPackageRequest(app.Id, "IGNORED", "Auto Basic 1", "BASIC", "Desc", null, 1, false, 1, 10, 0, "ACTIVE", "DRAFT", 10m, 100m, "USD", "MONTHLY", "FLAT_RATE"),
                "00000000-0000-4000-8000-000000000001",
                CancellationToken.None);

            Assert.Null(firstBasic.ErrorCode);
            Assert.NotNull(firstBasic.Package);
            Assert.StartsWith(expectedBasicPrefix, firstBasic.Package.PackageCode);

            var secondBasic = await command.CreateAsync(
                new CreateApplicationPackageRequest(app.Id, null, "Auto Basic 2", "BASIC", "Desc", null, 2, false, 1, 20, 0, "ACTIVE", "DRAFT", 20m, 200m, "USD", "MONTHLY", "FLAT_RATE"),
                "00000000-0000-4000-8000-000000000001",
                CancellationToken.None);

            Assert.Null(secondBasic.ErrorCode);
            Assert.NotNull(secondBasic.Package);
            Assert.StartsWith(expectedBasicPrefix, secondBasic.Package.PackageCode);
            Assert.NotEqual(firstBasic.Package.PackageCode, secondBasic.Package.PackageCode);

            var firstAdv = await command.CreateAsync(
                new CreateApplicationPackageRequest(app.Id, null, "Auto Adv 1", "ADVANCED", "Desc", null, 3, false, 1, 50, 0, "ACTIVE", "DRAFT", 50m, 500m, "USD", "MONTHLY", "FLAT_RATE"),
                "00000000-0000-4000-8000-000000000001",
                CancellationToken.None);

            Assert.Null(firstAdv.ErrorCode);
            Assert.NotNull(firstAdv.Package);
            Assert.StartsWith(expectedAdvPrefix, firstAdv.Package.PackageCode);

            // Immutability check in PostgreSQL
            var immutableError = await command.UpdateAsync(
                firstBasic.Package.Id,
                new UpdateApplicationPackageRequest("MANUAL_CHANGE", null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null),
                "00000000-0000-4000-8000-000000000001",
                CancellationToken.None);
            Assert.Equal("PACKAGE_CODE_IMMUTABLE", immutableError.ErrorCode);

            // Existing package codes remain preserved
            var afterPackages = await repository.ListByApplicationAsync(app.Id, CancellationToken.None);
            foreach (var original in existingPackages)
            {
                Assert.Contains(afterPackages, item => item.Id == original.Id && item.PackageCode == original.PackageCode);
            }
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }

    [LookupDatabaseFact]
    public async Task Package_code_generation_is_concurrency_safe_in_postgres()
    {
        var configuration = new ConfigurationManager();
        var rawUrl = Environment.GetEnvironmentVariable("NEXA_LOOKUP_TEST_DATABASE_URL");
        configuration["Database:Auth:ConnectionString"] = rawUrl;
        configuration["Database:Apps:ConnectionString"] = rawUrl;

        var authConn = DependencyInjection.ResolveConnectionString(configuration, "Database:Auth:ConnectionString", "NEXA_LOOKUP_TEST_DATABASE_URL", "nexa_auth");
        var appsConn = DependencyInjection.ResolveConnectionString(configuration, "Database:Apps:ConnectionString", "NEXA_LOOKUP_TEST_DATABASE_URL", "nexa_app_manager");

        var tempAppId = Guid.NewGuid().ToString();
        var tempAppCode = $"CONC{Random.Shared.Next(100, 999)}";
        var actorId = "00000000-0000-4000-8000-000000000001";
        var now = DateTime.UtcNow;

        await using (var setupDb = new AppsDbContext(new DbContextOptionsBuilder<AppsDbContext>().UseNpgsql(appsConn).Options))
        {
            await setupDb.Database.ExecuteSqlRawAsync("""
                INSERT INTO "nexa_app_manager"."Application"
                  ("id", "code", "name", "status", "clientId", "ownerId", "createdBy", "updatedBy", "createdAt", "updatedAt", "publicationStatus", "isPubliclyVisible", "allowSelfSubscribe")
                VALUES ({0}, {1}, 'Concurrency Test App', 'DRAFT', {2}, {3}, {3}, {3}, {4}, {4}, 'DRAFT', false, true)
                """, new object[] { tempAppId, tempAppCode, Guid.NewGuid().ToString(), actorId, now });
        }

        try
        {
            var tasks = Enumerable.Range(1, 4).Select(async index =>
            {
                await using var authDb = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseNpgsql(authConn).Options);
                await using var appsDb = new AppsDbContext(new DbContextOptionsBuilder<AppsDbContext>().UseNpgsql(appsConn).Options);
                var command = new ApplicationPackageCommand(
                    new ApplicationPackageRepository(appsDb, new CodeSequenceGenerator(appsDb)),
                    new LookupQuery(new LookupRepository(authDb)));

                return await command.CreateAsync(
                    new CreateApplicationPackageRequest(tempAppId, null, $"Concurrent Basic {index}", "BASIC", null, null, index, false, 1, 10, 0, "ACTIVE", "DRAFT", 10m, 100m, "USD", "MONTHLY", "FLAT_RATE"),
                    actorId,
                    CancellationToken.None);
            }).ToArray();

            var results = await Task.WhenAll(tasks);
            Assert.All(results, result =>
            {
                Assert.Null(result.ErrorCode);
                Assert.NotNull(result.Package);
            });

            var codes = results.Select(result => result.Package!.PackageCode).OrderBy(code => code).ToArray();
            Assert.Equal(
                new[]
                {
                    $"PKG_{tempAppCode}_BSC_0001",
                    $"PKG_{tempAppCode}_BSC_0002",
                    $"PKG_{tempAppCode}_BSC_0003",
                    $"PKG_{tempAppCode}_BSC_0004"
                },
                codes);
        }
        finally
        {
            await using var cleanupDb = new AppsDbContext(new DbContextOptionsBuilder<AppsDbContext>().UseNpgsql(appsConn).Options);
            await cleanupDb.Database.ExecuteSqlRawAsync(
                """DELETE FROM "nexa_app_manager"."catalog_audit_logs" WHERE "entityType" = 'APPLICATION_PACKAGE' AND "details"->>'applicationId' = {0}""",
                new object[] { tempAppId });
            await cleanupDb.Database.ExecuteSqlRawAsync(
                """DELETE FROM "nexa_app_manager"."ApplicationCodeSequence" WHERE "companyCode" = {0}""",
                new object[] { $"PKG:{tempAppId}" });
            await cleanupDb.Database.ExecuteSqlRawAsync(
                """DELETE FROM "nexa_app_manager"."Application" WHERE "id" = {0}""",
                new object[] { tempAppId });
        }
    }

    private sealed class FakePackageTierLookupRepository : ILookupRepository
    {
        public Task<LookupCategoryDto?> GetActiveCategoryAsync(string code, CancellationToken cancellationToken)
        {
            if (code != PackageCodeGenerator.PackageTypeLookupCategory)
                return Task.FromResult<LookupCategoryDto?>(null);

            return Task.FromResult<LookupCategoryDto?>(new LookupCategoryDto(code, new[]
            {
                new LookupValueDto(Guid.NewGuid(), "BASIC", "Basic", 10, true, true),
                new LookupValueDto(Guid.NewGuid(), "ADVANCED", "Advanced", 20, true, true),
                new LookupValueDto(Guid.NewGuid(), "PREMIUM", "Premium", 30, true, true),
                new LookupValueDto(Guid.NewGuid(), "ENTERPRISE", "Enterprise", 40, true, true),
                new LookupValueDto(Guid.NewGuid(), "CUSTOM", "Custom", 50, true, true),
            }));
        }

        public Task<LookupCategoryDto?> GetManagedCategoryAsync(string code, CancellationToken cancellationToken)
            => GetActiveCategoryAsync(code, cancellationToken);

        public Task<LookupWriteResult> CreateValueAsync(string categoryCode, CreateLookupValueRequest request, string actorId, CancellationToken cancellationToken)
            => Task.FromResult(new LookupWriteResult(null, "NOT_IMPLEMENTED"));

        public Task<LookupWriteResult> UpdateValueAsync(string categoryCode, Guid id, UpdateLookupValueRequest request, string actorId, CancellationToken cancellationToken)
            => Task.FromResult(new LookupWriteResult(null, "NOT_IMPLEMENTED"));
    }

    private sealed class InMemoryApplicationPackageRepository : IApplicationPackageRepository
    {
        private readonly Dictionary<string, string> applications;
        private readonly List<ApplicationPackageDto> packages = [];
        private readonly Dictionary<(string Scope, string Type), int> sequences = new();

        public InMemoryApplicationPackageRepository(Dictionary<string, string> applications)
        {
            this.applications = applications;
        }

        public Task<IReadOnlyCollection<ApplicationPackageDto>> ListByApplicationAsync(string applicationId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<ApplicationPackageDto>>(packages.Where(item => item.ApplicationId == applicationId).ToArray());

        public Task<ApplicationPackageDto?> GetByIdAsync(string packageId, CancellationToken cancellationToken)
            => Task.FromResult(packages.FirstOrDefault(item => item.Id == packageId));

        public Task<ApplicationPackageMutationResult> CreateAsync(CreateApplicationPackageRequest request, string packageTypeCode, string actorId, CancellationToken cancellationToken)
        {
            if (!applications.TryGetValue(request.ApplicationId, out var appCode))
                return Task.FromResult(new ApplicationPackageMutationResult(null, "APPLICATION_NOT_FOUND"));

            var key = ($"PKG:{request.ApplicationId}", packageTypeCode);
            var next = sequences.TryGetValue(key, out var current) ? current + 1 : 1;
            sequences[key] = next;

            var code = PackageCodeGenerator.FormatCode(appCode, packageTypeCode, next);
            var now = DateTime.UtcNow;
            var dto = new ApplicationPackageDto(
                Guid.NewGuid().ToString(),
                request.ApplicationId,
                code,
                request.PackageName,
                request.Description,
                request.ShortDescription,
                request.Tier ?? "CUSTOM",
                request.PublicationStatus ?? "DRAFT",
                request.Status ?? "ACTIVE",
                request.DisplayOrder ?? 1,
                request.IsHighlighted ?? false,
                request.MinimumUsers ?? 1,
                request.MaximumUsers ?? 0,
                request.TrialDays ?? 0,
                request.MonthlyPrice ?? 0m,
                request.AnnualPrice ?? 0m,
                request.Currency ?? "USD",
                request.BillingCycle ?? "MONTHLY",
                request.PricingModel ?? "FLAT_RATE",
                now,
                now,
                null);
            packages.Add(dto);
            return Task.FromResult(new ApplicationPackageMutationResult(dto, null));
        }

        public Task<ApplicationPackageMutationResult> UpdateAsync(string packageId, UpdateApplicationPackageRequest request, string actorId, CancellationToken cancellationToken)
        {
            var index = packages.FindIndex(item => item.Id == packageId);
            if (index < 0)
                return Task.FromResult(new ApplicationPackageMutationResult(null, "PACKAGE_NOT_FOUND"));

            var existing = packages[index];
            if (!string.IsNullOrWhiteSpace(request.PackageCode) &&
                !string.Equals(request.PackageCode.Trim(), existing.PackageCode, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new ApplicationPackageMutationResult(null, "PACKAGE_CODE_IMMUTABLE"));
            }

            var updated = existing with
            {
                PackageName = request.PackageName ?? existing.PackageName,
                Tier = request.Tier ?? existing.Tier,
                MonthlyPrice = request.MonthlyPrice ?? existing.MonthlyPrice,
                UpdatedAt = DateTime.UtcNow
            };
            packages[index] = updated;
            return Task.FromResult(new ApplicationPackageMutationResult(updated, null));
        }

        public Task<bool> DeleteAsync(string packageId, string actorId, CancellationToken cancellationToken)
            => Task.FromResult(packages.RemoveAll(item => item.Id == packageId) > 0);

        public Task<PublishPackagesResult> PublishSnapshotAsync(string applicationId, string? changeNote, string actorId, CancellationToken cancellationToken)
            => Task.FromResult(new PublishPackagesResult(Guid.NewGuid().ToString(), 1, DateTime.UtcNow, null));
    }
}
