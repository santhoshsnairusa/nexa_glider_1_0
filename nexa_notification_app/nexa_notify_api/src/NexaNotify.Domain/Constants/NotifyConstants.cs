namespace NexaNotify.Domain.Constants;

public static class NotifyConstants
{
    public static class CredentialScopes
    {
        public const string EventsPublish = "events:publish";
        public const string EventsRead = "events:read";
        public const string RulesRead = "rules:read";
        public const string WebhooksManage = "webhooks:manage";

        public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            EventsPublish, EventsRead, RulesRead, WebhooksManage
        };
    }

    public static class RuleStatuses
    {
        public const string Draft = "DRAFT";
        public const string Active = "ACTIVE";
        public const string Paused = "PAUSED";

        public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Draft, Active, Paused
        };
    }

    public static class TargetTypes
    {
        public const string User = "USER";
        public const string Role = "ROLE";
        public const string Page = "PAGE";
        public const string Component = "COMPONENT";
        public const string Resource = "RESOURCE";
        public const string Integration = "INTEGRATION";

        public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            User, Role, Page, Component, Resource, Integration
        };
    }

    public static class ActionTypes
    {
        public const string Inbox = "INBOX";
        public const string Email = "EMAIL";
        public const string Toast = "TOAST";
        public const string BadgeInvalidate = "BADGE_INVALIDATE";
        public const string DataInvalidate = "DATA_INVALIDATE";
        public const string UpdatePrompt = "UPDATE_PROMPT";
        public const string Webhook = "WEBHOOK";

        public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Inbox, Email, Toast, BadgeInvalidate, DataInvalidate, UpdatePrompt, Webhook
        };

        public static readonly IReadOnlySet<string> Realtime = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Inbox, Toast, BadgeInvalidate, DataInvalidate, UpdatePrompt
        };
    }

    public static class ChannelTypes
    {
        public const string Webhook = "WEBHOOK";
        public const string SmtpEmail = "SMTP_EMAIL";
        public const string InApp = "IN_APP";
        // Future / Coming Soon connectors
        public const string Gmail = "GMAIL";
        public const string MicrosoftMail = "MICROSOFT_MAIL";
        public const string Imap = "IMAP";
        public const string MobilePush = "MOBILE_PUSH";
        public const string Sms = "SMS";
        public const string Pager = "PAGER";

        public static readonly IReadOnlySet<string> SupportedConnections = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Webhook, SmtpEmail
        };

        public static readonly IReadOnlySet<string> ComingSoon = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Gmail, MicrosoftMail, Imap, MobilePush, Sms, Pager
        };
    }

    public static class JobStatuses
    {
        public const string Pending = "PENDING";
        public const string Processing = "PROCESSING";
        public const string Succeeded = "SUCCEEDED";
        public const string Retrying = "RETRYING";
        public const string Failed = "FAILED";
        public const string Suppressed = "SUPPRESSED";
    }

    public static class ConditionOperators
    {
        public const string Eq = "eq";
        public const string Neq = "neq";
        public const string Gt = "gt";
        public const string Gte = "gte";
        public const string Lt = "lt";
        public const string Lte = "lte";
        public const string Contains = "contains";
        public const string StartsWith = "startsWith";
        public const string In = "in";
        public const string Exists = "exists";

        public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Eq, Neq, Gt, Gte, Lt, Lte, Contains, StartsWith, In, Exists
        };
    }
}
