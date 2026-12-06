using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;
using NexaService.Infrastructure.Persistence.Apps;

namespace NexaService.IntegrationTests;

public sealed class PublicCatalogTests
{
    [PublicCatalogDatabaseFact]
    public async Task Public_catalog_detail_and_pricing_queries_match_postgres_columns()
    {
        var connectionString = Environment.GetEnvironmentVariable("NEXA_APPS_TEST_DATABASE_URL")!;
        var options = new DbContextOptionsBuilder<AppsDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        await using var db = new AppsDbContext(options);
        var repository = new PublicCatalogRepository(db);

        var catalog = await repository.GetCatalogAsync(new PublicCatalogQuery(null, null, null, "name", 1, 9), CancellationToken.None);
        Assert.NotNull(catalog);

        foreach (var product in catalog.Products)
        {
            var detail = await repository.GetApplicationAsync(product.Id, CancellationToken.None);
            Assert.NotNull(detail);
            Assert.Equal(product.Id, detail.Id);

            // Pricing may be null if an app has no packages/publications yet, but must never throw SQL errors
            _ = await repository.GetPricingAsync(product.Id, CancellationToken.None);
        }
    }
}

public sealed class PublicCatalogDatabaseFactAttribute : FactAttribute
{
    public PublicCatalogDatabaseFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("NEXA_APPS_TEST_DATABASE_URL")))
            Skip = "Set NEXA_APPS_TEST_DATABASE_URL to run read-only PostgreSQL public catalog verification.";
    }
}
