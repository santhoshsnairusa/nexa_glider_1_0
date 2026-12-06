using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using NexaNotify.Api.Authentication;
using NexaNotify.Api.Hubs;
using NexaNotify.Application.Abstractions;
using NexaNotify.Infrastructure;
using NexaNotify.Infrastructure.Channels;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddSignalR();

builder.Services.AddCors(options =>
{
    options.AddPolicy("NexaNotifyUi", policy => policy
        .SetIsOriginAllowed(origin =>
        {
            var configured = new[]
            {
                Environment.GetEnvironmentVariable("NOTIFY_UI_ORIGIN"),
                Environment.GetEnvironmentVariable("MANAGER_UI_ORIGIN"),
                Environment.GetEnvironmentVariable("AUTH_UI_ORIGIN"),
                Environment.GetEnvironmentVariable("HELP_UI_ORIGIN"),
                builder.Configuration["Cors:NotifyUiOrigin"]
            };
            var normalized = origin.TrimEnd('/');
            if (configured.Any(c => !string.IsNullOrWhiteSpace(c) && string.Equals(c.TrimEnd('/'), normalized, StringComparison.OrdinalIgnoreCase)))
                return true;

            var allowedCsv = Environment.GetEnvironmentVariable("ALLOWED_ORIGINS") ?? builder.Configuration["Cors:AllowedOrigins"];
            if (!string.IsNullOrWhiteSpace(allowedCsv))
            {
                foreach (var item in allowedCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (string.Equals(item.TrimEnd('/'), normalized, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            if (builder.Environment.IsDevelopment() &&
                (normalized.StartsWith("http://localhost:", StringComparison.OrdinalIgnoreCase) ||
                 normalized.StartsWith("http://127.0.0.1:", StringComparison.OrdinalIgnoreCase)))
                return true;

            return false;
        })
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
});

builder.Services.AddNexaNotifyInfrastructure(builder.Configuration, builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IWebhookDispatcher, SignedWebhookDispatcher>(c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddSingleton<IRealtimeDispatcher, SignalRRealtimeDispatcher>();

var signingKey = Environment.GetEnvironmentVariable("JWT_PRIVATE_KEY");
if (string.IsNullOrWhiteSpace(signingKey))
    signingKey = builder.Configuration["Authentication:Tokens:SigningKey"] ?? string.Empty;
var issuer = builder.Configuration["Authentication:Tokens:Issuer"] ?? Environment.GetEnvironmentVariable("JWT_ISSUER") ?? "nexaware-identity";
var audience = builder.Configuration["Authentication:Tokens:Audience"] ?? Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? "nexaware-apps";

var authBuilder = builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddScheme<ApiKeyAuthenticationOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthenticationOptions.SchemeName, _ => { });

if (Encoding.UTF8.GetByteCount(signingKey) >= 32)
{
    authBuilder.AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                // SignalR WebSockets pass bearer token in query string for /hubs/notifications only
                var accessToken = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(accessToken) && context.HttpContext.Request.Path.StartsWithSegments("/hubs/notifications"))
                    context.Token = accessToken;
                return Task.CompletedTask;
            }
        };
    });
}

builder.Services.AddAuthorization();

var notifyConn = DependencyInjection.ResolveConnectionString(builder.Configuration, "Database:Notify:ConnectionString", "NEXA_NOTIFY_DATABASE_URL", "nexa_notify");
var healthBuilder = builder.Services.AddHealthChecks();
if (!string.IsNullOrWhiteSpace(notifyConn))
    healthBuilder.AddNpgSql(notifyConn, name: "nexa-notify-db");

var app = builder.Build();

var apiPathBase = (Environment.GetEnvironmentVariable("NOTIFY_API_PATH_BASE") ?? builder.Configuration["PathBase"])?.Trim();
if (!string.IsNullOrWhiteSpace(apiPathBase) && apiPathBase != "/")
{
    var normalizedBase = "/" + apiPathBase.Trim('/');
    app.UsePathBase(normalizedBase);
}

app.UseForwardedHeaders();
app.UseCors("NexaNotifyUi");
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.UseSwaggerUI(options =>
{
    var swaggerEndpoint = !string.IsNullOrWhiteSpace(apiPathBase) && apiPathBase != "/"
        ? $"/{apiPathBase.Trim('/')}/openapi/v1.json"
        : "/openapi/v1.json";
    options.SwaggerEndpoint(swaggerEndpoint, "NexaNotify API v1");
    options.RoutePrefix = "swagger";
});

app.MapHealthChecks("/health");
app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications");

app.Run();

public partial class Program { }
