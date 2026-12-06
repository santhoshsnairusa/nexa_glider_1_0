using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text;
using NexaNotify.Application.Abstractions;
using NexaNotify.Application.Contracts;

namespace NexaNotify.Infrastructure.Channels;

public sealed class SmtpEmailOptions
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;
}

public sealed class SmtpEmailChannelAdapter : IEmailChannelAdapter
{
    private readonly SmtpEmailOptions defaults;

    public SmtpEmailChannelAdapter(SmtpEmailOptions defaults) => this.defaults = defaults;

    public async Task<EmailDispatchResult> SendAsync(EmailDispatchRequest request, CancellationToken cancellationToken = default)
    {
        var host = string.IsNullOrWhiteSpace(request.HostOverride) ? defaults.Host : request.HostOverride;
        var port = request.PortOverride ?? defaults.Port;
        var enableSsl = request.EnableSslOverride ?? defaults.EnableSsl;
        var user = string.IsNullOrWhiteSpace(request.UserNameOverride) ? defaults.UserName : request.UserNameOverride;
        var pass = string.IsNullOrWhiteSpace(request.PasswordOverride) ? defaults.Password : request.PasswordOverride;
        var from = string.IsNullOrWhiteSpace(request.FromOverride) ? defaults.From : request.FromOverride;

        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from))
            return new EmailDispatchResult(false, "SMTP host or sender address is not configured.");

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(from),
                Subject = request.Subject,
                Body = request.HtmlBody,
                IsBodyHtml = true
            };
            message.To.Add(request.ToEmail);

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = enableSsl,
                Timeout = 15000
            };
            if (!string.IsNullOrWhiteSpace(user))
                client.Credentials = new NetworkCredential(user, pass);

            await client.SendMailAsync(message, cancellationToken);
            return new EmailDispatchResult(true, null, $"smtp-{Guid.NewGuid():N}");
        }
        catch (Exception ex)
        {
            return new EmailDispatchResult(false, $"SMTP send failed: {ex.Message}");
        }
    }
}

public sealed class SignedWebhookDispatcher : IWebhookDispatcher
{
    private readonly HttpClient httpClient;
    private readonly IWebhookSignatureService signatureService;

    public SignedWebhookDispatcher(HttpClient httpClient, IWebhookSignatureService signatureService)
    {
        this.httpClient = httpClient;
        this.signatureService = signatureService;
    }

    public async Task<WebhookDispatchResult> DispatchAsync(
        Uri endpointUri,
        string secret,
        Guid eventId,
        Guid deliveryJobId,
        string eventType,
        string rawJsonPayload,
        CancellationToken cancellationToken = default)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var signature = signatureService.ComputeSignature(secret, timestamp, rawJsonPayload);

        using var req = new HttpRequestMessage(HttpMethod.Post, endpointUri)
        {
            Content = new StringContent(rawJsonPayload, Encoding.UTF8, "application/json")
        };
        req.Headers.Add("X-Nexa-Signature", signature);
        req.Headers.Add("X-Nexa-Event-Id", eventId.ToString());
        req.Headers.Add("X-Nexa-Delivery-Id", deliveryJobId.ToString());
        req.Headers.Add("X-Nexa-Event-Type", eventType);

        try
        {
            using var resp = await httpClient.SendAsync(req, cancellationToken);
            var code = (int)resp.StatusCode;
            if (resp.IsSuccessStatusCode)
                return new WebhookDispatchResult(true, code, null, deliveryJobId.ToString("N"));

            var bodySnippet = await resp.Content.ReadAsStringAsync(cancellationToken);
            if (bodySnippet.Length > 300) bodySnippet = bodySnippet[..300];
            return new WebhookDispatchResult(false, code, $"Webhook returned HTTP {code}: {bodySnippet}");
        }
        catch (Exception ex)
        {
            return new WebhookDispatchResult(false, null, $"Webhook HTTP error: {ex.Message}");
        }
    }
}

public sealed class RealtimeDispatchOptions
{
    public string ApiInternalBaseUrl { get; set; } = string.Empty;
    public string InternalDispatchKey { get; set; } = string.Empty;
}

public sealed class HttpRealtimeDispatcher : IRealtimeDispatcher
{
    private readonly HttpClient httpClient;
    private readonly RealtimeDispatchOptions options;

    public HttpRealtimeDispatcher(HttpClient httpClient, RealtimeDispatchOptions options)
    {
        this.httpClient = httpClient;
        this.options = options;
    }

    public async Task<bool> DispatchAsync(RealtimeDispatchMessage message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.ApiInternalBaseUrl) || string.IsNullOrWhiteSpace(options.InternalDispatchKey))
            return false;

        try
        {
            var url = $"{options.ApiInternalBaseUrl.TrimEnd('/')}/api/internal/realtime/dispatch";
            using var req = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = JsonContent.Create(message)
            };
            req.Headers.Add("X-Nexa-Internal-Key", options.InternalDispatchKey);
            using var resp = await httpClient.SendAsync(req, cancellationToken);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}
