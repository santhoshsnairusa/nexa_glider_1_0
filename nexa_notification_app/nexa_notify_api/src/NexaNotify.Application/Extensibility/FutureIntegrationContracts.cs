using NexaNotify.Domain.Constants;

namespace NexaNotify.Application.Extensibility;

public sealed record ConnectorCapabilityDescriptor(
    string ChannelType,
    string DisplayName,
    string Category,
    string Availability, // "AVAILABLE" | "COMING_SOON"
    bool IsPaidChannel,
    string Description,
    IReadOnlyCollection<string> RequiredSecrets);

public sealed record ChannelConnectorRequest(
    string TenantId,
    string ChannelType,
    string Destination,
    string? Subject,
    string Body,
    IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record ChannelConnectorResult(
    bool Succeeded,
    string StatusCode,
    string Message,
    string? ProviderMessageId = null);

/// <summary>
/// Extension interface for future notification channel adapters (Gmail, Microsoft Mail, IMAP,
/// Mobile Push, SMS, Pager). Deferred connectors must return COMING_SOON and never simulate delivery.
/// </summary>
public interface INotificationChannelConnector
{
    ConnectorCapabilityDescriptor Descriptor { get; }
    Task<ChannelConnectorResult> SendAsync(ChannelConnectorRequest request, CancellationToken cancellationToken = default);
}

public sealed class DeferredChannelConnector : INotificationChannelConnector
{
    public ConnectorCapabilityDescriptor Descriptor { get; }

    public DeferredChannelConnector(ConnectorCapabilityDescriptor descriptor)
    {
        Descriptor = descriptor;
    }

    public Task<ChannelConnectorResult> SendAsync(ChannelConnectorRequest request, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new ChannelConnectorResult(
            Succeeded: false,
            StatusCode: "CONNECTOR_COMING_SOON",
            Message: $"{Descriptor.DisplayName} ({Descriptor.ChannelType}) is marked Coming Soon and cannot deliver messages yet."));
    }
}

public static class ConnectorCatalog
{
    public static IReadOnlyCollection<ConnectorCapabilityDescriptor> All { get; } =
    [
        new(NotifyConstants.ChannelTypes.Webhook, "Signed Webhooks", "Integration", "AVAILABLE", false,
            "HMAC-SHA256 signed HTTP webhook deliveries with SSRF protection and exponential retries.", ["signingSecret"]),
        new(NotifyConstants.ChannelTypes.SmtpEmail, "SMTP Email", "Email", "AVAILABLE", false,
            "Standards-based SMTP email adapter with per-connection or environment credentials.", ["smtpPassword"]),
        new(NotifyConstants.ChannelTypes.Gmail, "Gmail API", "Email", "COMING_SOON", false,
            "OAuth2 Gmail workspace mail sender connector (deferred).", ["oauthClientSecret", "refreshToken"]),
        new(NotifyConstants.ChannelTypes.MicrosoftMail, "Microsoft 365 / Graph Mail", "Email", "COMING_SOON", false,
            "Microsoft Graph Mail.Send connector for Entra ID tenants (deferred).", ["clientSecret"]),
        new(NotifyConstants.ChannelTypes.Imap, "IMAP / Mailbox Bridge", "Email", "COMING_SOON", false,
            "Bidirectional mailbox sync and reply ingestion connector (deferred).", ["imapPassword"]),
        new(NotifyConstants.ChannelTypes.MobilePush, "Mobile Push (FCM / APNs)", "Push", "COMING_SOON", false,
            "Native iOS and Android push notifications with device token registry (deferred).", ["providerKey"]),
        new(NotifyConstants.ChannelTypes.Sms, "Transactional SMS", "Paid Messaging", "COMING_SOON", true,
            "Carrier SMS delivery with opt-in consent, credits, and spending limits (deferred).", ["providerApiKey"]),
        new(NotifyConstants.ChannelTypes.Pager, "Incident Pager / On-Call", "Incident", "COMING_SOON", true,
            "Escalation pager connector for PagerDuty / Opsgenie alerting (deferred).", ["routingKey"])
    ];
}

// Reserved commercial/governance extension interfaces (billing deferred until paid channels are enabled)

public sealed record QuotaCheckResult(bool Allowed, int Used, int Limit, string? Reason);

public interface IQuotaPolicyService
{
    Task<QuotaCheckResult> CheckEventQuotaAsync(string tenantId, CancellationToken cancellationToken = default);
}

public sealed record ConsentCheckResult(bool HasConsent, string? ConsentSource, DateTime? CapturedAtUtc);

public interface IConsentRegistry
{
    Task<ConsentCheckResult> VerifyRecipientConsentAsync(string tenantId, string channelType, string recipientAddress, CancellationToken cancellationToken = default);
}

public sealed record CreditReserveResult(bool Allowed, decimal RemainingCredits, string? ReservationId, string? Reason);

public interface ICreditLedgerService
{
    Task<CreditReserveResult> ReserveCreditsAsync(string tenantId, string channelType, decimal estimatedCost, CancellationToken cancellationToken = default);
}

public interface ISpendingLimitGuard
{
    Task<bool> IsWithinMonthlyLimitAsync(string tenantId, decimal projectedSpend, CancellationToken cancellationToken = default);
}

public sealed record ProviderCostRecord(string TenantId, string ChannelType, string ProviderMessageId, decimal ActualCost, string Currency, DateTime SettledAtUtc);

public interface IProviderCostReconciler
{
    Task RecordSettledCostAsync(ProviderCostRecord record, CancellationToken cancellationToken = default);
}

public sealed class DefaultNoOpQuotaPolicyService : IQuotaPolicyService
{
    public Task<QuotaCheckResult> CheckEventQuotaAsync(string tenantId, CancellationToken cancellationToken = default)
        => Task.FromResult(new QuotaCheckResult(true, 0, 100_000, "Soft quota telemetry active; billing deferred."));
}
