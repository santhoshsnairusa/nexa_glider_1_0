using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Integrations;

public sealed class NexaNotifyPublisherOptions
{
    public string ApiBaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>
/// Publishes Nexa Apps Manager domain events to NexaNotify over HTTP using a scoped API key.
/// Preserves strict service boundaries (never accesses nexa_notify database directly).
/// </summary>
public sealed class HttpSalesRequestEventPublisher : ISalesRequestEventPublisher
{
    private static readonly HttpClient SharedClient = new() { Timeout = TimeSpan.FromSeconds(5) };

    private readonly NexaNotifyPublisherOptions options;
    private readonly ILogger<HttpSalesRequestEventPublisher> logger;

    public HttpSalesRequestEventPublisher(
        NexaNotifyPublisherOptions options,
        ILogger<HttpSalesRequestEventPublisher> logger)
    {
        this.options = options;
        this.logger = logger;
    }

    public async Task PublishSalesRequestSubmittedAsync(SalesRequestDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.ApiBaseUrl) || string.IsNullOrWhiteSpace(options.ApiKey))
        {
            logger.LogDebug("NexaNotify sales_request.submitted publish skipped: NOTIFY_API_BASE_URL or NOTIFY_API_KEY is not configured.");
            return;
        }

        var endpoint = $"{options.ApiBaseUrl.TrimEnd('/')}/api/v1/events/publish";
        var requesterName = !string.IsNullOrWhiteSpace(request.BusinessName)
            ? request.BusinessName!
            : (!string.IsNullOrWhiteSpace(request.ContactName) ? request.ContactName! : request.ContactEmail);

        var body = new
        {
            eventType = "sales_request.submitted",
            version = "1.0",
            idempotencyKey = $"sales-request-submitted-{request.Id}",
            correlationId = request.RequestNumber,
            payload = new
            {
                requestId = request.Id,
                requestNumber = request.RequestNumber,
                applicationId = request.ApplicationId,
                applicationName = request.ApplicationName,
                packageId = request.PackageId,
                packageName = request.PackageName,
                billingCycle = request.BillingCycle,
                requestedSeats = request.RequestedSeats,
                quotedPrice = request.QuotedPrice ?? 0m,
                currency = request.Currency,
                accountType = request.AccountType,
                customerRelationship = request.CustomerRelationship,
                requesterName,
                contactEmail = request.ContactEmail,
                source = request.Source,
                notes = request.Notes ?? string.Empty
            }
        };

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = JsonContent.Create(body)
            };
            message.Headers.Add("X-Nexa-Api-Key", options.ApiKey);

            using var response = await SharedClient.SendAsync(message, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "NexaNotify publish for sales request {RequestNumber} returned HTTP {StatusCode}.",
                    request.RequestNumber,
                    (int)response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to publish sales_request.submitted for {RequestNumber} to NexaNotify.", request.RequestNumber);
        }
    }
}
