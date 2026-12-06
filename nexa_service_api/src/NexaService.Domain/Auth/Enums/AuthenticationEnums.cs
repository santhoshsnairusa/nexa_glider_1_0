namespace NexaService.Domain.Auth.Enums;

public enum AuthUserStatus
{
    Pending,
    Active,
    Suspended,
    Locked,
    Disabled
}

public enum ExternalIdentityProvider
{
    Credentials,
    Google,
    MicrosoftEntraId,
    LinkedIn
}

public enum RefreshTokenStatus
{
    Active,
    Rotated,
    Revoked,
    Expired
}
