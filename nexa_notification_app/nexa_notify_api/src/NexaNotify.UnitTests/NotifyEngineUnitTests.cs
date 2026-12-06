using System.Text.Json;
using NexaNotify.Application.Contracts;
using NexaNotify.Application.Engine;
using NexaNotify.Application.Extensibility;
using NexaNotify.Domain.Constants;
using NexaNotify.Domain.Entities;
using NexaNotify.Infrastructure.Security;
using Xunit;

namespace NexaNotify.UnitTests;

public sealed class NotifyEngineUnitTests
{
    [Fact]
    public void PayloadSchemaValidator_validates_required_types_ranges_and_enums()
    {
        var schema = JsonDocument.Parse("""
            {
              "type": "object",
              "required": ["invoiceId", "amount", "severity"],
              "properties": {
                "invoiceId": { "type": "string", "minLength": 3 },
                "amount": { "type": "number", "minimum": 1 },
                "severity": { "type": "string", "enum": ["INFO", "WARNING", "CRITICAL"] }
              }
            }
            """).RootElement;

        var valid = JsonDocument.Parse("""{"invoiceId":"INV-100","amount":250.5,"severity":"CRITICAL"}""").RootElement;
        Assert.Empty(PayloadSchemaValidator.Validate(schema, valid));

        var invalid = JsonDocument.Parse("""{"invoiceId":"A","amount":0,"severity":"UNKNOWN"}""").RootElement;
        var errors = PayloadSchemaValidator.Validate(schema, invalid);
        Assert.Equal(3, errors.Count);
    }

    [Fact]
    public void RuleConditionEvaluator_evaluates_nested_declarative_conditions()
    {
        var payload = JsonDocument.Parse("""
            {
              "order": { "total": 1250, "region": "EU-WEST", "tags": ["vip", "priority"] },
              "customerEmail": "ops@acme.test"
            }
            """).RootElement;

        var conditions = new[]
        {
            new RuleConditionSpec("order.total", "gte", JsonDocument.Parse("1000").RootElement),
            new RuleConditionSpec("order.region", "startsWith", JsonDocument.Parse("\"EU\"").RootElement),
            new RuleConditionSpec("order.tags", "contains", JsonDocument.Parse("\"vip\"").RootElement),
            new RuleConditionSpec("customerEmail", "exists", JsonDocument.Parse("true").RootElement)
        };

        Assert.True(RuleConditionEvaluator.EvaluateAll(conditions, payload));

        var failing = new[] { new RuleConditionSpec("order.total", "lt", JsonDocument.Parse("500").RootElement) };
        Assert.False(RuleConditionEvaluator.EvaluateAll(failing, payload));
    }

    [Fact]
    public void TemplateRenderer_renders_placeholders_and_html_encodes_for_email()
    {
        var payload = JsonDocument.Parse("""{"user":{"name":"<script>alert(1)</script>"},"invoiceId":"INV-42"}""").RootElement;
        var plain = TemplateRenderer.Render("Hello {{user.name}} - {{invoiceId}}", payload, htmlEncode: false);
        var html = TemplateRenderer.Render("Hello {{user.name}} - {{invoiceId}}", payload, htmlEncode: true);

        Assert.Equal("Hello <script>alert(1)</script> - INV-42", plain);
        Assert.Contains("&lt;script&gt;", html);
        Assert.DoesNotContain("<script>", html);
    }

    [Fact]
    public void WebhookSignatureService_signs_verifies_and_rejects_tampering_or_replay()
    {
        var svc = new WebhookSignatureService();
        var secret = "super-secret-signing-key-123456";
        var now = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
        var body = """{"eventType":"invoice.paid","amount":99}""";

        var sig = svc.ComputeSignature(secret, now.ToUnixTimeSeconds(), body);
        Assert.True(svc.VerifySignature(secret, sig, body, TimeSpan.FromMinutes(5), now));
        Assert.False(svc.VerifySignature(secret, sig, body + " ", TimeSpan.FromMinutes(5), now));
        Assert.False(svc.VerifySignature("wrong-secret-key-123456", sig, body, TimeSpan.FromMinutes(5), now));
        Assert.False(svc.VerifySignature(secret, sig, body, TimeSpan.FromMinutes(5), now.AddMinutes(10)));
    }

    [Theory]
    [InlineData("http://hooks.example.com/notify", "INSECURE_WEBHOOK_URL")]
    [InlineData("https://localhost/hook", "SSRF_BLOCKED")]
    [InlineData("https://127.0.0.1/hook", "SSRF_BLOCKED")]
    [InlineData("https://169.254.169.254/latest/meta-data", "SSRF_BLOCKED")]
    [InlineData("https://10.0.0.5/internal", "SSRF_BLOCKED")]
    [InlineData("https://192.168.1.10/internal", "SSRF_BLOCKED")]
    [InlineData("https://user:pass@hooks.example.com/notify", "INVALID_WEBHOOK_URL")]
    public async Task WebhookDestinationValidator_blocks_ssrf_and_insecure_urls(string url, string expectedCode)
    {
        var validator = new WebhookDestinationValidator(new WebhookDestinationValidatorOptions { AllowInsecureHttpInDevelopment = false });
        var result = await validator.ValidateAsync(url);
        Assert.False(result.Succeeded);
        Assert.Equal(expectedCode, result.ErrorCode);
    }

    [Fact]
    public async Task WebhookDestinationValidator_allows_valid_public_https_destination()
    {
        var validator = new WebhookDestinationValidator();
        var result = await validator.ValidateAsync("https://hooks.partner-example.invalid/v1/events");
        Assert.True(result.Succeeded);
    }

    [Fact]
    public void QuietHoursEvaluator_suppresses_interruptive_channels_but_keeps_durable_inbox()
    {
        var pref = new UserPreference
        {
            InAppEnabled = true,
            EmailEnabled = true,
            ToastEnabled = true,
            QuietHoursEnabled = true,
            QuietHoursStart = "22:00",
            QuietHoursEnd = "07:00",
            TimeZoneId = "UTC",
            MutedCategoriesJson = "[\"MARKETING\"]"
        };

        var atMidnight = new DateTime(2026, 12, 5, 23, 30, 0, DateTimeKind.Utc);
        Assert.True(QuietHoursEvaluator.IsSuppressed(pref, NotifyConstants.ActionTypes.Email, "BILLING", atMidnight));
        Assert.True(QuietHoursEvaluator.IsSuppressed(pref, NotifyConstants.ActionTypes.Toast, "BILLING", atMidnight));
        Assert.False(QuietHoursEvaluator.IsSuppressed(pref, NotifyConstants.ActionTypes.Inbox, "BILLING", atMidnight));
        Assert.True(QuietHoursEvaluator.IsSuppressed(pref, NotifyConstants.ActionTypes.Inbox, "MARKETING", atMidnight));
    }

    [Fact]
    public async Task SecretProtector_and_DeferredConnectors_enforce_security_and_coming_soon_contract()
    {
        var protector = new AesGcmSecretProtector(new SecretProtectorOptions { MasterKey = "unit-test-master-key-32-chars-minimum" });
        var cipher = protector.Protect("webhook-signing-secret-xyz");
        Assert.StartsWith("v1:", cipher);
        Assert.NotEqual("webhook-signing-secret-xyz", cipher);
        Assert.Equal("webhook-signing-secret-xyz", protector.Unprotect(cipher));

        var smsDescriptor = ConnectorCatalog.All.Single(c => c.ChannelType == NotifyConstants.ChannelTypes.Sms);
        var deferred = new DeferredChannelConnector(smsDescriptor);
        var res = await deferred.SendAsync(new ChannelConnectorRequest("t1", "SMS", "+15551234567", null, "Test"));
        Assert.False(res.Succeeded);
        Assert.Equal("CONNECTOR_COMING_SOON", res.StatusCode);
    }
}
