namespace NexaService.Infrastructure.Authentication;

public sealed class TokenOptions
{
    public const string SectionName = "Authentication:Tokens";

    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "nexaware-identity";
    public string Audience { get; set; } = "nexaware-apps";
    public int AccessTokenLifetimeMinutes { get; set; } = 60;
    public int RefreshTokenLifetimeDays { get; set; } = 7;
}
