using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NexaService.Application.Features.Apps;
using NexaService.Infrastructure;
using NexaService.Infrastructure.Persistence.Apps;

namespace NexaService.IntegrationTests;

public class ApplicationFeatureTests
{
    [Theory]
    [InlineData("BOOLEAN", "BOOL")]
    [InlineData("FEATURE", "FEAT")]
    [InlineData("MODULE", "MOD")]
    [InlineData("SUB_FEATURE", "SUBF")]
    [InlineData("NUMERIC_LIMIT", "NUM")]
    [InlineData("STORAGE_LIMIT", "STOR")]
    [InlineData("APPLICATION", "APP")]
    [InlineData("CATEGORY", "CAT")]
    [InlineData("CUSTOM_TYPE", "CUST")]
    public void Feature_code_generator_derives_three_to_four_letter_prefix(string featureType, string expectedPrefix)
    {
        Assert.Equal(expectedPrefix, FeatureCodeGenerator.GetPrefix(featureType));
    }

    [Fact]
    public void Feature_code_generator_increments_existing_codes_for_prefix()
    {
        Assert.Equal("BOOL-0001", FeatureCodeGenerator.GenerateNextCode("BOOLEAN", Array.Empty<string>()));
        Assert.Equal("BOOL-0005", FeatureCodeGenerator.GenerateNextCode("BOOLEAN", new[] { "BOOL-0001", "BOOL-0004", "FEAT-0099" }));
        Assert.Equal("MOD-0002", FeatureCodeGenerator.GenerateNextCode("MODULE", new[] { "MOD-0001" }));
    }

    [Fact]
    public async Task Feature_command_allows_null_code_for_auto_generation_and_filters_suggestions_by_valid_type()
    {
        var repository = new InMemoryFeatureSuggestionRepository();
        var command = new ApplicationFeatureCommand(repository);

        var created = await command.CreateFeatureAsync(
            "app-1",
            new CreateApplicationFeatureRequest(null, "Smart Alerts", "Notify users", "CORE", null, "MODULE", null, 1, null, "ACTIVE", true, true, false, false, null, true),
            "actor-1",
            CancellationToken.None);

        Assert.Null(created.ErrorCode);
        Assert.NotNull(created.Feature);
        Assert.Equal("MOD-0001", created.Feature.FeatureCode);

        var suggestions = await command.ListSuggestionsByTypeAsync(" module ", CancellationToken.None);
        Assert.Single(suggestions);
        Assert.Equal("Smart Alerts", suggestions.Single().FeatureName);

        var invalidSuggestions = await command.ListSuggestionsByTypeAsync("INVALID_TYPE", CancellationToken.None);
        Assert.Empty(invalidSuggestions);
    }

    [LookupDatabaseFact]
    public async Task Feature_repository_auto_generates_code_and_lists_suggestions_by_type_in_postgres()
    {
        var configuration = new ConfigurationManager();
        configuration["Database:Apps:ConnectionString"] = Environment.GetEnvironmentVariable("NEXA_LOOKUP_TEST_DATABASE_URL");
        var connection = DependencyInjection.ResolveConnectionString(configuration, "Database:Apps:ConnectionString", "NEXA_LOOKUP_TEST_DATABASE_URL", "nexa_app_manager");
        await using var db = new AppsDbContext(new DbContextOptionsBuilder<AppsDbContext>().UseNpgsql(connection).Options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            var applicationId = await db.Applications.AsNoTracking().Select(item => item.Id).FirstAsync();
            var repository = new ApplicationFeatureRepository(db);

            var existingFeatureSuggestions = await repository.ListSuggestionsByTypeAsync("FEATURE", CancellationToken.None);
            Assert.NotEmpty(existingFeatureSuggestions);
            Assert.All(existingFeatureSuggestions, item => Assert.Equal("FEATURE", item.FeatureType));

            var first = await repository.CreateFeatureAsync(
                applicationId,
                new CreateApplicationFeatureRequest(null, "AutoCode Module One", "Desc", "CORE", null, "MODULE", null, 1, null, "ACTIVE", true, true, false, false, null, true),
                "00000000-0000-4000-8000-000000000001",
                CancellationToken.None);

            Assert.Null(first.ErrorCode);
            Assert.NotNull(first.Feature);
            Assert.StartsWith("MOD-", first.Feature.FeatureCode);

            var second = await repository.CreateFeatureAsync(
                applicationId,
                new CreateApplicationFeatureRequest(null, "AutoCode Module Two", "Desc", "CORE", null, "MODULE", null, 2, null, "ACTIVE", true, true, false, false, null, true),
                "00000000-0000-4000-8000-000000000001",
                CancellationToken.None);

            Assert.Null(second.ErrorCode);
            Assert.NotNull(second.Feature);
            Assert.NotEqual(first.Feature.FeatureCode, second.Feature.FeatureCode);

            var moduleSuggestions = await repository.ListSuggestionsByTypeAsync("MODULE", CancellationToken.None);
            Assert.Contains(moduleSuggestions, item => item.FeatureName == "AutoCode Module One");
            Assert.Contains(moduleSuggestions, item => item.FeatureName == "AutoCode Module Two");
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }

    private sealed class InMemoryFeatureSuggestionRepository : IApplicationFeatureRepository
    {
        private readonly List<ApplicationFeatureDto> items = [];

        public Task<IReadOnlyCollection<FeatureCategoryDto>> ListCategoriesAsync(string applicationId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<FeatureCategoryDto>>(Array.Empty<FeatureCategoryDto>());

        public Task<FeatureOperationResult> CreateCategoryAsync(string applicationId, FeatureCategoryRequest request, string actorId, CancellationToken cancellationToken)
            => Task.FromResult(new FeatureOperationResult(null, null, "NOT_IMPLEMENTED"));

        public Task<IReadOnlyCollection<ApplicationFeatureDto>> ListFeaturesAsync(string applicationId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<ApplicationFeatureDto>>(items.Where(item => item.ApplicationId == applicationId).ToList());

        public Task<IReadOnlyCollection<FeatureSuggestionDto>> ListSuggestionsByTypeAsync(string featureType, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<FeatureSuggestionDto>>(
                items.Where(item => item.FeatureType == featureType && item.Status != "RETIRED")
                    .Select(item => new FeatureSuggestionDto(item.FeatureName, item.Description, item.FeatureType, item.Category, item.DefaultUnit))
                    .ToList());

        public Task<ApplicationFeatureDto?> GetFeatureAsync(string applicationId, string featureId, CancellationToken cancellationToken)
            => Task.FromResult(items.FirstOrDefault(item => item.ApplicationId == applicationId && item.Id == featureId));

        public Task<FeatureOperationResult> CreateFeatureAsync(string applicationId, CreateApplicationFeatureRequest request, string actorId, CancellationToken cancellationToken)
        {
            var featureType = request.FeatureType ?? "BOOLEAN";
            var code = request.FeatureCode ?? FeatureCodeGenerator.GenerateNextCode(featureType, items.Where(item => item.ApplicationId == applicationId).Select(item => item.FeatureCode));
            var dto = new ApplicationFeatureDto(
                Guid.NewGuid().ToString(),
                applicationId,
                code,
                request.FeatureName,
                request.Description,
                request.Category ?? "CORE",
                request.CategoryId,
                featureType,
                request.DisplayOrder ?? 1,
                request.Icon,
                request.IsPubliclyVisible ?? true,
                request.IsAvailableForSubscription ?? true,
                request.IsIndependentlySellable ?? false,
                request.IsOptionalAddon ?? false,
                request.DefaultUnit,
                request.IsActive ?? true,
                request.ParentFeatureId,
                null,
                "INCLUDED",
                request.Status ?? "ACTIVE",
                actorId,
                actorId,
                DateTime.UtcNow,
                DateTime.UtcNow);
            items.Add(dto);
            return Task.FromResult(new FeatureOperationResult(dto, null, null));
        }

        public Task<FeatureOperationResult> UpdateFeatureAsync(string applicationId, string featureId, UpdateApplicationFeatureRequest request, string actorId, CancellationToken cancellationToken)
            => Task.FromResult(new FeatureOperationResult(null, null, "NOT_IMPLEMENTED"));

        public Task<FeatureOperationResult> RetireFeatureAsync(string applicationId, string featureId, string actorId, CancellationToken cancellationToken)
            => Task.FromResult(new FeatureOperationResult(null, null, "NOT_IMPLEMENTED"));
    }
}
