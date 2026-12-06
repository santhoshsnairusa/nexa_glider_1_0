using System.Net;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Authentication.OAuth.Claims;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using NexaService.Infrastructure;
using NexaService.Infrastructure.Authentication;
using NexaService.Api.Authorization;
using NexaService.Infrastructure.Persistence.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddCors(options =>
{
    options.AddPolicy("NexaAuthApp", policy => policy
        .SetIsOriginAllowed(origin =>
        {
            var normalizedOrigin = origin.TrimEnd('/');
            if (normalizedOrigin is "http://localhost:5173" or "http://127.0.0.1:5173"
                or "http://localhost:5174" or "http://127.0.0.1:5174"
                or "http://localhost:5175" or "http://127.0.0.1:5175"
                or "http://localhost:5176" or "http://127.0.0.1:5176"
                or "http://localhost:5185" or "http://127.0.0.1:5185"
                or "http://localhost:5186" or "http://127.0.0.1:5186") return true;
            var authOrigin = Environment.GetEnvironmentVariable("AUTH_UI_ORIGIN")?.TrimEnd('/');
            var managerOrigin = Environment.GetEnvironmentVariable("MANAGER_UI_ORIGIN")?.TrimEnd('/');
            var helpOrigin = Environment.GetEnvironmentVariable("HELP_UI_ORIGIN")?.TrimEnd('/');
            var notifyOrigin = Environment.GetEnvironmentVariable("NOTIFY_UI_ORIGIN")?.TrimEnd('/');
            if (string.Equals(normalizedOrigin, authOrigin, StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalizedOrigin, managerOrigin, StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalizedOrigin, helpOrigin, StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalizedOrigin, notifyOrigin, StringComparison.OrdinalIgnoreCase)) return true;

            var allowedEmbedOrigins = Environment.GetEnvironmentVariable("ALLOWED_EMBED_ORIGINS")
                ?? builder.Configuration["ALLOWED_EMBED_ORIGINS"];
            if (!string.IsNullOrWhiteSpace(allowedEmbedOrigins))
            {
                foreach (var allowed in allowedEmbedOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (string.Equals(allowed.TrimEnd('/'), normalizedOrigin, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        })
        .AllowAnyHeader()
        .AllowAnyMethod());
});
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    var trustedProxyIps = Environment.GetEnvironmentVariable("TRUSTED_PROXY_IPS");
    if (!string.IsNullOrWhiteSpace(trustedProxyIps))
    {
        foreach (var proxy in trustedProxyIps.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (IPAddress.TryParse(proxy, out var address)) options.KnownProxies.Add(address);
        }
    }
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("recovery", limiter =>
    {
        limiter.PermitLimit = 5;
        limiter.Window = TimeSpan.FromMinutes(15);
        limiter.QueueLimit = 0;
    });
    options.AddPolicy("email-lookup", context =>
        System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});
builder.Services.AddNexaInfrastructure(builder.Configuration);

var authConnection = DependencyInjection.ResolveConnectionString(builder.Configuration, "Database:Auth:ConnectionString", "NEXA_AUTH_DATABASE_URL", "nexa_auth");
var appsConnection = DependencyInjection.ResolveConnectionString(builder.Configuration, "Database:Apps:ConnectionString", "NEXA_APPS_DATABASE_URL", "nexa_app_manager");

var signingKey = Environment.GetEnvironmentVariable("JWT_PRIVATE_KEY");
if (string.IsNullOrWhiteSpace(signingKey)) signingKey = builder.Configuration["Authentication:Tokens:SigningKey"] ?? string.Empty;
var issuer = builder.Configuration["Authentication:Tokens:Issuer"] ?? Environment.GetEnvironmentVariable("JWT_ISSUER") ?? "nexaware-identity";
var audience = builder.Configuration["Authentication:Tokens:Audience"] ?? Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? "nexaware-apps";

if (Encoding.UTF8.GetByteCount(signingKey) >= 32)
{
    builder.Services
        .AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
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
                OnTokenValidated = async context =>
                {
                    var userId = context.Principal?.FindFirst("sub")?.Value;
                    var authVersionText = context.Principal?.FindFirst("authVersion")?.Value;
                    if (string.IsNullOrWhiteSpace(userId) || !int.TryParse(authVersionText, out var tokenAuthVersion))
                    {
                        context.Fail("Invalid authorization session.");
                        return;
                    }

                    await using var scope = context.HttpContext.RequestServices.CreateAsyncScope();
                    var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
                    var current = await db.Users.AsNoTracking()
                        .Where(user => user.Id == userId)
                        .Select(user => new { user.Status, user.AuthVersion })
                        .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
                    if (current is null || current.Status != "ACTIVE" || current.AuthVersion != tokenAuthVersion)
                    {
                        context.Fail("Authorization session is no longer valid.");
                    }
                }
            };
        });
}

builder.Services.AddAuthentication()
    .AddCookie("ExternalCookie");

var googleClientId = builder.Configuration["AUTH_GOOGLE_ID"] ?? Environment.GetEnvironmentVariable("AUTH_GOOGLE_ID") ?? string.Empty;
var googleClientSecret = builder.Configuration["AUTH_GOOGLE_SECRET"] ?? Environment.GetEnvironmentVariable("AUTH_GOOGLE_SECRET") ?? string.Empty;
if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    builder.Services.AddAuthentication()
        .AddOpenIdConnect("google", options =>
        {
            options.SignInScheme = "ExternalCookie";
            options.ClientId = googleClientId;
            options.ClientSecret = googleClientSecret;
            options.Authority = "https://accounts.google.com";
            options.CallbackPath = "/api/auth/callback/google";
            options.ResponseType = "code";
            options.UsePkce = true;
            options.SaveTokens = false;
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.Scope.Add("email");
            options.MapInboundClaims = false;
            options.TokenValidationParameters.ValidateIssuer = true;
            options.TokenValidationParameters.ValidIssuer = "https://accounts.google.com";
            options.TokenValidationParameters.ValidAudience = googleClientId;
            options.TokenValidationParameters.ValidateAudience = true;
        });
}

var entraClientId = builder.Configuration["AUTH_MICROSOFT_ENTRA_ID_ID"] ?? Environment.GetEnvironmentVariable("AUTH_MICROSOFT_ENTRA_ID_ID") ?? string.Empty;
var entraClientSecret = builder.Configuration["AUTH_MICROSOFT_ENTRA_ID_SECRET"] ?? Environment.GetEnvironmentVariable("AUTH_MICROSOFT_ENTRA_ID_SECRET") ?? string.Empty;
var entraIssuer = builder.Configuration["AUTH_MICROSOFT_ENTRA_ID_ISSUER"] ?? Environment.GetEnvironmentVariable("AUTH_MICROSOFT_ENTRA_ID_ISSUER") ?? "https://login.microsoftonline.com/common/v2.0";
if (!string.IsNullOrWhiteSpace(entraClientId) && !string.IsNullOrWhiteSpace(entraClientSecret))
{
    builder.Services.AddAuthentication()
        .AddOpenIdConnect("microsoft-entra-id", options =>
        {
            options.SignInScheme = "ExternalCookie";
            options.ClientId = entraClientId;
            options.ClientSecret = entraClientSecret;
            options.Authority = entraIssuer;
            options.CallbackPath = "/api/auth/callback/microsoft-entra-id";
            options.ResponseType = "code";
            options.UsePkce = true;
            options.SaveTokens = false;
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.Scope.Add("email");
            options.MapInboundClaims = false;
            options.TokenValidationParameters.ValidAudience = entraClientId;
            options.TokenValidationParameters.ValidateAudience = true;
        });
}

var linkedInClientId = builder.Configuration["AUTH_LINKEDIN_ID"] ?? Environment.GetEnvironmentVariable("AUTH_LINKEDIN_ID") ?? string.Empty;
var linkedInClientSecret = builder.Configuration["AUTH_LINKEDIN_SECRET"] ?? Environment.GetEnvironmentVariable("AUTH_LINKEDIN_SECRET") ?? string.Empty;
if (!string.IsNullOrWhiteSpace(linkedInClientId) && !string.IsNullOrWhiteSpace(linkedInClientSecret))
{
    builder.Services.AddAuthentication()
        .AddOAuth("linkedin", options =>
        {
            options.SignInScheme = "ExternalCookie";
            options.ClientId = linkedInClientId;
            options.ClientSecret = linkedInClientSecret;
            options.CallbackPath = "/api/auth/callback/linkedin";
            options.AuthorizationEndpoint = "https://www.linkedin.com/oauth/v2/authorization";
            options.TokenEndpoint = "https://www.linkedin.com/oauth/v2/accessToken";
            options.UserInformationEndpoint = "https://api.linkedin.com/v2/userinfo";
            options.UsePkce = true;
            options.SaveTokens = false;
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.Scope.Add("email");
            options.ClaimActions.Add(new JsonKeyClaimAction(System.Security.Claims.ClaimTypes.NameIdentifier, string.Empty, "sub"));
            options.ClaimActions.Add(new JsonKeyClaimAction(System.Security.Claims.ClaimTypes.Name, string.Empty, "name"));
            options.ClaimActions.Add(new JsonKeyClaimAction(System.Security.Claims.ClaimTypes.Email, string.Empty, "email"));
            options.ClaimActions.Add(new JsonKeyClaimAction("given_name", string.Empty, "given_name"));
            options.ClaimActions.Add(new JsonKeyClaimAction("family_name", string.Empty, "family_name"));
            options.ClaimActions.Add(new JsonKeyClaimAction("picture", string.Empty, "picture"));
        });
}

builder.Services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
builder.Services.AddScoped<IAuthorizationHandler, AppsAdminHandler>();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AppsAdminAccess", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.AddRequirements(new AppsAdminRequirement());
    });

    foreach (var permission in new[] { "ROLE_VIEW", "ROLE_MANAGE", "PERMISSION_VIEW", "PERMISSION_MANAGE", "USER_VIEW", "USER_CREATE", "USER_UPDATE", "USER_DISABLE", "USER_ASSIGN_ROLE", "TENANT_MANAGE_USERS", "APPLICATION_ASSIGN_USER", "AUDIT_VIEW" })
    {
        options.AddPolicy("Permission:" + permission, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.AddRequirements(new PermissionRequirement(permission));
        });
    }
});

var healthChecks = builder.Services.AddHealthChecks();
if (!string.IsNullOrWhiteSpace(authConnection))
    healthChecks.AddNpgSql(authConnection, name: "auth-database", tags: ["ready", "database"]);
if (!string.IsNullOrWhiteSpace(appsConnection))
    healthChecks.AddNpgSql(appsConnection, name: "apps-database", tags: ["ready", "database"]);

var app = builder.Build();

app.UseHttpsRedirection();
app.UseForwardedHeaders();
app.UseCors("NexaAuthApp");
app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers["X-Correlation-ID"].ToString();
    if (string.IsNullOrWhiteSpace(correlationId) || correlationId.Length > 128 ||
        correlationId.Any(character => char.IsControl(character)))
        correlationId = Guid.NewGuid().ToString("N");
    context.TraceIdentifier = correlationId;
    context.Response.Headers["X-Correlation-ID"] = correlationId;
    await next();
    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("NexaService.Request");
    logger.LogInformation("{Method} {Path} responded {StatusCode} with correlation {CorrelationId}",
        context.Request.Method, context.Request.Path, context.Response.StatusCode, correlationId);
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready")
});

app.MapGet("/swagger/v1/swagger.json", () => Results.Json(new
{
    openapi = "3.0.1",
    info = new { title = "NexaService API", version = "1.0" },
    servers = new[] { new { url = "/" } },
    paths = new Dictionary<string, object>
    {
        ["/api/auth/register"] = new { post = new { summary = "Register a local user", responses = new Dictionary<string, object> { ["201"] = new { description = "Created" }, ["400"] = new { description = "Invalid input" }, ["409"] = new { description = "Email already exists" } } } },
        ["/api/auth/login"] = new { post = new { summary = "Validate local credentials", responses = new Dictionary<string, object> { ["200"] = new { description = "Validated" }, ["401"] = new { description = "Invalid credentials" } } } },
        ["/api/auth/token"] = new { post = new { summary = "Issue application access and refresh tokens", responses = new Dictionary<string, object> { ["200"] = new { description = "Tokens issued" }, ["403"] = new { description = "Access denied" } } } },
        ["/api/auth/token/refresh"] = new { post = new { summary = "Rotate a refresh token", responses = new Dictionary<string, object> { ["200"] = new { description = "Rotated" }, ["403"] = new { description = "Invalid or compromised token" } } } },
        ["/api/auth/token/revoke"] = new { post = new { summary = "Revoke a refresh token", responses = new Dictionary<string, object> { ["200"] = new { description = "Revoked" } } } },
        ["/api/auth/logout"] = new { post = new { summary = "Logout and revoke the application token family", responses = new Dictionary<string, object> { ["200"] = new { description = "Logged out" } } } },
        ["/api/auth/me"] = new { get = new { summary = "Get authenticated profile" }, patch = new { summary = "Update authenticated profile" } },
        ["/api/auth/me/change-password"] = new { post = new { summary = "Change current password" } },
        ["/api/auth/me/change-email"] = new { post = new { summary = "Request secure email change" } },
        ["/api/auth/forgot-password"] = new { post = new { summary = "Request password reset" } },
        ["/api/auth/reset-password"] = new { post = new { summary = "Reset password with a single-use token" } },
        ["/api/auth/verify-email"] = new { post = new { summary = "Verify email" } },
        ["/api/auth/verify-email/resend"] = new { post = new { summary = "Resend email verification" } },
        ["/api/auth/roles"] = new { get = new { summary = "List roles" } },
        ["/api/auth/users/{userId}/roles"] = new { get = new { summary = "List user role assignments" }, post = new { summary = "Assign role" } },
        ["/api/auth/users/{userId}/roles/{assignmentId}"] = new { delete = new { summary = "Revoke role assignment" } },
        ["/api/auth/users/{userId}/permissions"] = new { get = new { summary = "Get effective permissions" } },
        ["/api/auth/users/search"] = new { get = new { summary = "Search users" } },
        ["/api/auth/audit/search"] = new { get = new { summary = "Search audit logs" } }
    }
}));

app.MapGet("/swagger/index.html", () => Results.Content("""
<!doctype html>
<html>
<head>
  <meta charset="utf-8" />
  <title>NexaService API</title>
  <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/swagger-ui-dist@5/swagger-ui.css" />
</head>
<body>
  <div id="swagger-ui"></div>
  <script src="https://cdn.jsdelivr.net/npm/swagger-ui-dist@5/swagger-ui-bundle.js"></script>
  <script>
    window.onload = () => SwaggerUIBundle({ url: '/swagger/v1/swagger.json', dom_id: '#swagger-ui' });
  </script>
</body>
</html>
""", "text/html"));

app.Run();
