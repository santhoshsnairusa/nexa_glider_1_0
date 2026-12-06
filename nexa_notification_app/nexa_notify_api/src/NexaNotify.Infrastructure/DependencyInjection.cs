using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NexaNotify.Application.Abstractions;
using NexaNotify.Application.Engine;
using NexaNotify.Application.Extensibility;
using NexaNotify.Application.Services;
using NexaNotify.Infrastructure.Channels;
using NexaNotify.Infrastructure.Persistence;
using NexaNotify.Infrastructure.Security;

namespace NexaNotify.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddNexaNotifyInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment)
    {
        var notifyConn = ResolveConnectionString(configuration, "Database:Notify:ConnectionString", "NEXA_NOTIFY_DATABASE_URL", "nexa_notify");
        services.AddDbContext<NotifyDbContext>(options =>
        {
            if (!string.IsNullOrWhiteSpace(notifyConn))
                options.UseNpgsql(notifyConn);
        });

        var masterKey = Environment.GetEnvironmentVariable("NOTIFY_SECRET_ENCRYPTION_KEY")
            ?? configuration["Security:SecretEncryptionKey"]
            ?? Environment.GetEnvironmentVariable("JWT_PRIVATE_KEY")
            ?? "dev-only-notify-encryption-key-replace-in-production";

        services.AddSingleton(new SecretProtectorOptions { MasterKey = masterKey });
        services.AddSingleton<ISecretProtector, AesGcmSecretProtector>();
        services.AddSingleton<IApiKeyHasher, Sha256ApiKeyHasher>();
        services.AddSingleton<IWebhookSignatureService, WebhookSignatureService>();

        var allowHttpDev = isDevelopment &&
            string.Equals(Environment.GetEnvironmentVariable("ALLOW_INSECURE_DEV_WEBHOOKS") ?? configuration["Webhooks:AllowInsecureHttpInDevelopment"], "true", StringComparison.OrdinalIgnoreCase);
        services.AddSingleton(new WebhookDestinationValidatorOptions { AllowInsecureHttpInDevelopment = allowHttpDev });
        services.AddSingleton<IWebhookDestinationValidator, WebhookDestinationValidator>();

        services.AddSingleton(new SmtpEmailOptions
        {
            Host = configuration["Email:Host"] ?? Environment.GetEnvironmentVariable("SMTP_HOST") ?? string.Empty,
            Port = int.TryParse(configuration["Email:Port"] ?? Environment.GetEnvironmentVariable("SMTP_PORT"), out var port) ? port : 587,
            EnableSsl = bool.TryParse(configuration["Email:EnableSsl"] ?? Environment.GetEnvironmentVariable("SMTP_ENABLE_SSL"), out var ssl) && ssl,
            UserName = configuration["Email:UserName"] ?? Environment.GetEnvironmentVariable("SMTP_USER") ?? string.Empty,
            Password = configuration["Email:Password"] ?? Environment.GetEnvironmentVariable("SMTP_PASS") ?? string.Empty,
            From = configuration["Email:From"] ?? Environment.GetEnvironmentVariable("SMTP_FROM") ?? string.Empty
        });
        services.AddScoped<IEmailChannelAdapter, SmtpEmailChannelAdapter>();

        services.AddSingleton(new RealtimeDispatchOptions
        {
            ApiInternalBaseUrl = Environment.GetEnvironmentVariable("NOTIFY_API_INTERNAL_URL") ?? configuration["Realtime:ApiInternalBaseUrl"] ?? string.Empty,
            InternalDispatchKey = Environment.GetEnvironmentVariable("NOTIFY_INTERNAL_DISPATCH_KEY") ?? configuration["Realtime:InternalDispatchKey"] ?? masterKey
        });

        // Register deferred Coming Soon channel connectors (never simulate delivery)
        foreach (var descriptor in ConnectorCatalog.All.Where(d => d.Availability == "COMING_SOON"))
        {
            services.AddSingleton<INotificationChannelConnector>(new DeferredChannelConnector(descriptor));
        }
        services.AddSingleton<IQuotaPolicyService, DefaultNoOpQuotaPolicyService>();

        // Repositories & Application services
        services.AddScoped<INotifyRepository, NotifyRepository>();
        services.AddScoped<ApplicationRegistryService>();
        services.AddScoped<EventCatalogService>();
        services.AddScoped<ConnectionService>();
        services.AddScoped<TemplateService>();
        services.AddScoped<RuleService>();
        services.AddScoped<InboxPreferenceService>();
        services.AddScoped<DeliveryMonitoringService>();
        services.AddScoped<EventPublishService>();
        services.AddScoped<OutboxProcessingService>();
        services.AddScoped<DeliveryProcessingService>();

        return services;
    }

    public static string ResolveConnectionString(IConfiguration configuration, string key, string envUrlKey, string schema)
    {
        var raw = configuration[key];
        if (string.IsNullOrWhiteSpace(raw))
            raw = Environment.GetEnvironmentVariable(envUrlKey);
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return raw;
        }

        var uri = new Uri(raw);
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort ? 5432 : uri.Port,
            Database = uri.AbsolutePath.Trim('/'),
            Username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : string.Empty,
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
            SearchPath = schema
        };
        return builder.ConnectionString;
    }
}
