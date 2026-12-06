using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Infrastructure;
using NexaService.Infrastructure.Persistence.Auth;

namespace NexaService.IntegrationTests;

public class UserSearchTests
{
    [LookupDatabaseFact]
    public async Task Search_matches_active_users_by_full_name_and_email_case_insensitively()
    {
        var configuration = new ConfigurationManager();
        configuration["Database:Auth:ConnectionString"] = Environment.GetEnvironmentVariable("NEXA_LOOKUP_TEST_DATABASE_URL");
        var connection = DependencyInjection.ResolveConnectionString(configuration, "Database:Auth:ConnectionString", "NEXA_LOOKUP_TEST_DATABASE_URL", "nexa_auth");
        await using var db = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseNpgsql(connection).Options);
        var user = await db.Users.AsNoTracking().FirstAsync(value => value.Status == "ACTIVE" && value.FirstName != null && value.LastName != null);
        var repository = new AccountRepository(db);

        var byEmail = await repository.SearchUsersAsync(new UserSearchRequest(user.Email.ToUpperInvariant(), "ACTIVE", 1, 100, null, null));
        var byName = await repository.SearchUsersAsync(new UserSearchRequest($"{user.FirstName} {user.LastName}".ToUpperInvariant(), "ACTIVE", 1, 100, null, null));

        Assert.Contains(byEmail.Items, value => value.Id == user.Id);
        Assert.Contains(byName.Items, value => value.Id == user.Id);
        Assert.All(byName.Items, value => Assert.Equal("ACTIVE", value.Status));
    }
}