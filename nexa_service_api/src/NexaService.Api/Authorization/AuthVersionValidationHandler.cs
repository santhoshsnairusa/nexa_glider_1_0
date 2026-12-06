using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using NexaService.Infrastructure.Persistence.Auth;

namespace NexaService.Api.Authorization;

public static class AuthVersionValidation
{
    public static void Configure(JwtBearerOptions options, IServiceProvider services)
    {
        var existing = options.Events ?? new JwtBearerEvents();
        options.Events = existing;
        existing.OnTokenValidated = async context =>
        {
            var userId = context.Principal?.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(userId))
            {
                context.Fail("Missing subject claim.");
                return;
            }

            var authVersionClaim = context.Principal?.FindFirst("authVersion")?.Value;
            if (!int.TryParse(authVersionClaim, out var authVersion))
            {
                context.Fail("Missing auth version claim.");
                return;
            }

            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
            var current = await db.Users.AsNoTracking()
                .Where(user => user.Id == userId)
                .Select(user => new { user.Status, user.AuthVersion })
                .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

            if (current is null || current.Status != "ACTIVE" || current.AuthVersion != authVersion)
            {
                context.Fail("Authorization session is no longer valid.");
            }
        };
    }
}
