using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NexaService.Infrastructure.Persistence;
using NexaService.Infrastructure.Persistence.Apps;
using NexaService.Infrastructure.Persistence.Auth;
using NexaService.Application.Features.Auth.Interfaces;
using NexaService.Application.Features.Apps;
using NexaService.Application.Features.Auth.Commands;
using NexaService.Infrastructure.Authentication;
using NexaService.Infrastructure.Integrations;

namespace NexaService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddNexaInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var authConnection = ResolveConnectionString(configuration, "Database:Auth:ConnectionString", "NEXA_AUTH_DATABASE_URL", "nexa_auth");
        var appsConnection = ResolveConnectionString(configuration, "Database:Apps:ConnectionString", "NEXA_APPS_DATABASE_URL", "nexa_app_manager");

        var options = new DatabaseOptions
        {
            Auth = new DatabaseModuleOptions { ConnectionString = authConnection },
            Apps = new DatabaseModuleOptions { ConnectionString = appsConnection }
        };

        services.AddSingleton(options);

        services.AddScoped<IPasswordHasher, BcryptPasswordHasher>();
        var tokenOptions = new TokenOptions
        {
            SigningKey = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_PRIVATE_KEY"))
                ? Environment.GetEnvironmentVariable("JWT_PRIVATE_KEY")!
                : configuration["Authentication:Tokens:SigningKey"] ?? string.Empty,
            Issuer = configuration["Authentication:Tokens:Issuer"] ?? Environment.GetEnvironmentVariable("JWT_ISSUER") ?? "nexaware-identity",
            Audience = configuration["Authentication:Tokens:Audience"] ?? Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? "nexaware-apps",
            AccessTokenLifetimeMinutes = int.TryParse(configuration["Authentication:Tokens:AccessTokenLifetimeMinutes"] ?? Environment.GetEnvironmentVariable("ACCESS_TOKEN_LIFETIME_MINUTES"), out var accessMinutes) ? accessMinutes : 60,
            RefreshTokenLifetimeDays = int.TryParse(configuration["Authentication:Tokens:RefreshTokenLifetimeDays"] ?? Environment.GetEnvironmentVariable("REFRESH_TOKEN_LIFETIME_DAYS"), out var refreshDays) ? refreshDays : 7
        };
        services.AddSingleton(tokenOptions);

        services.AddScoped<IPasswordVerifier, BcryptPasswordVerifier>();
        services.AddScoped<ITokenService, AuthTokenService>();
        services.AddScoped<IRegistrationRepository, AuthRegistrationRepository>();
        services.AddScoped<ILoginRepository, AuthLoginRepository>();
        services.AddScoped<IExternalIdentityRepository, ExternalIdentityRepository>();
        services.AddScoped<RegisterUserCommand>();
        services.AddScoped<ValidateCredentialsCommand>();
        services.AddScoped<ExternalLoginCommand>();
        services.AddScoped<IRbacRepository, RbacRepository>();
        services.AddScoped<RbacCommand>();
        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<AccountCommand>();
        services.AddScoped<IAuditService, EfAuditService>();
        services.AddScoped<AuditCommand>();
        services.AddScoped<ILookupRepository, LookupRepository>();
        services.AddScoped<LookupQuery>();
        services.AddScoped<IVerificationRepository, VerificationRepository>();
        services.AddScoped<VerificationRecoveryCommand>();
        services.AddScoped<ICodeSequenceGenerator, CodeSequenceGenerator>();
        services.AddScoped<IApplicationRegistrationRepository, ApplicationRegistrationRepository>();
        services.AddScoped<ApplicationRegistrationCommand>();
        services.AddScoped<IApplicationPackageRepository, ApplicationPackageRepository>();
        services.AddScoped<ApplicationPackageCommand>();
        services.AddScoped<IAuthTenantRepository, AuthTenantRepository>();
        services.AddScoped<ISubscriberOnboardingRepository, SubscriberOnboardingRepository>();
        services.AddScoped<SubscriberTenantOnboardingCommand>();
        var notifyPublisherOptions = new NexaNotifyPublisherOptions
        {
            ApiBaseUrl = configuration["Notifications:ApiBaseUrl"] ?? Environment.GetEnvironmentVariable("NOTIFY_API_BASE_URL") ?? string.Empty,
            ApiKey = configuration["Notifications:ApiKey"] ?? Environment.GetEnvironmentVariable("NOTIFY_API_KEY") ?? string.Empty
        };
        services.AddSingleton(notifyPublisherOptions);
        services.AddScoped<ISalesRequestEventPublisher, HttpSalesRequestEventPublisher>();

        services.AddScoped<ISalesRequestRepository, SalesRequestRepository>();
        services.AddScoped<SalesRequestCommand>();
        services.AddScoped<IApplicationManagementRepository, ApplicationManagementRepository>();
        services.AddScoped<IApplicationUserScopeAuthRepository, ApplicationUserScopeAuthRepository>();
        services.AddScoped<ApplicationManagementCommand>();
        services.AddScoped<IApplicationReleaseRepository, ApplicationReleaseRepository>();
        services.AddScoped<ApplicationReleaseCommand>();
        services.AddScoped<IApplicationFeatureRepository, ApplicationFeatureRepository>();
        services.AddScoped<ApplicationFeatureCommand>();
        services.AddScoped<IApplicationSubscriptionRepository, ApplicationSubscriptionRepository>();
        services.AddScoped<ApplicationSubscriptionCommand>();
        services.AddScoped<IApplicationAccessRepository, ApplicationAccessRepository>();
        services.AddScoped<ApplicationAccessCommand>();
        services.AddScoped<IPublicCatalogRepository, PublicCatalogRepository>();
        services.AddScoped<PublicCatalogCommand>();
        services.AddScoped<IHelpAccessAuthRepository, HelpAccessAuthRepository>();
        services.AddScoped<IHelpAccessAppsRepository, HelpAccessAppsRepository>();
        services.AddScoped<HelpAccessCommand>();
        services.AddScoped<IDashboardContextAuthRepository, DashboardContextAuthRepository>();
        services.AddScoped<IDashboardContextAppsRepository, DashboardContextAppsRepository>();
        services.AddScoped<DashboardContextCommand>();
        services.AddScoped<IApplicationServiceRepository, ApplicationServiceRepository>();
        services.AddScoped<ApplicationServiceCommand>();

        var emailOptions = new EmailOptions
        {
            Host = configuration["Email:Host"] ?? Environment.GetEnvironmentVariable("SMTP_HOST") ?? "localhost",
            Port = int.TryParse(configuration["Email:Port"] ?? Environment.GetEnvironmentVariable("SMTP_PORT"), out var smtpPort) ? smtpPort : 587,
            EnableSsl = bool.TryParse(configuration["Email:EnableSsl"] ?? Environment.GetEnvironmentVariable("SMTP_ENABLE_SSL"), out var ssl) ? ssl : false,
            UserName = configuration["Email:UserName"] ?? Environment.GetEnvironmentVariable("SMTP_USER") ?? string.Empty,
            Password = configuration["Email:Password"] ?? Environment.GetEnvironmentVariable("SMTP_PASS") ?? string.Empty,
            From = configuration["Email:From"] ?? Environment.GetEnvironmentVariable("SMTP_FROM") ?? string.Empty
        };
        services.AddSingleton(emailOptions);
        services.AddScoped<IEmailSender, SmtpEmailSender>();

        services.AddDbContext<AuthDbContext>(db =>
        {
            if (!string.IsNullOrWhiteSpace(authConnection))
                db.UseNpgsql(authConnection);
        });

        services.AddDbContext<AppsDbContext>(db =>
        {
            if (!string.IsNullOrWhiteSpace(appsConnection))
                db.UseNpgsql(appsConnection);
        });

        return services;
    }

    public static string ResolveConnectionString(IConfiguration configuration, string key, string moduleUrlKey, string schema)
    {
        var value = configuration[key];
        if (string.IsNullOrWhiteSpace(value))
            value = Environment.GetEnvironmentVariable(moduleUrlKey);
        if (string.IsNullOrWhiteSpace(value))
            value = Environment.GetEnvironmentVariable("DATABASE_URL") ?? configuration["DATABASE_URL"];

        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        if (value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase))
        {
            var uri = new Uri(value);
            var builder = new NpgsqlConnectionStringBuilder
            {
                Host = uri.Host,
                Port = uri.IsDefaultPort ? 5432 : uri.Port,
                Database = uri.AbsolutePath.Trim('/'),
                SearchPath = schema,
                SslMode = SslMode.Prefer
            };

            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                var parts = uri.UserInfo.Split(':', 2);
                builder.Username = Uri.UnescapeDataString(parts[0]);
                if (parts.Length == 2)
                    builder.Password = Uri.UnescapeDataString(parts[1]);
            }

            var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
            foreach (var item in query)
            {
                var pair = item.Split('=', 2);
                if (pair.Length == 2)
                {
                    var name = Uri.UnescapeDataString(pair[0]);
                    var queryValue = Uri.UnescapeDataString(pair[1]);
                    if (name.Equals("sslmode", StringComparison.OrdinalIgnoreCase))
                        builder.SslMode = Enum.TryParse<SslMode>(queryValue, true, out var sslMode) ? sslMode : SslMode.Prefer;
                    if (name.Equals("search_path", StringComparison.OrdinalIgnoreCase) || name.Equals("schema", StringComparison.OrdinalIgnoreCase))
                        builder.SearchPath = queryValue;
                }
            }

            builder.SearchPath = schema;
            return builder.ConnectionString;
        }

        var directBuilder = new NpgsqlConnectionStringBuilder(value) { SearchPath = schema };
        return directBuilder.ConnectionString;
    }
}
