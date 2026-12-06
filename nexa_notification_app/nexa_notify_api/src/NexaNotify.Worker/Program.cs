using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NexaNotify.Application.Abstractions;
using NexaNotify.Application.Services;
using NexaNotify.Infrastructure;
using NexaNotify.Infrastructure.Channels;
using NexaNotify.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddNexaNotifyInfrastructure(builder.Configuration, builder.Environment.IsDevelopment());
builder.Services.AddHttpClient<IWebhookDispatcher, SignedWebhookDispatcher>(c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddHttpClient<IRealtimeDispatcher, HttpRealtimeDispatcher>(c => c.Timeout = TimeSpan.FromSeconds(5));

builder.Services.AddHostedService<OutboxPollingBackgroundService>();
builder.Services.AddHostedService<DeliveryJobBackgroundService>();

var host = builder.Build();
await host.RunAsync();

namespace NexaNotify.Worker
{
    public sealed class OutboxPollingBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory scopeFactory;
        private readonly ILogger<OutboxPollingBackgroundService> logger;

        public OutboxPollingBackgroundService(IServiceScopeFactory scopeFactory, ILogger<OutboxPollingBackgroundService> logger)
        {
            this.scopeFactory = scopeFactory;
            this.logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            logger.LogInformation("NexaNotify OutboxPollingBackgroundService started.");
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var processor = scope.ServiceProvider.GetRequiredService<OutboxProcessingService>();
                    var processed = await processor.ProcessBatchAsync(25, stoppingToken);
                    if (processed > 0)
                        logger.LogInformation("Processed {Count} NexaNotify outbox event(s).", processed);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error while processing NexaNotify outbox batch.");
                }

                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }

    public sealed class DeliveryJobBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory scopeFactory;
        private readonly ILogger<DeliveryJobBackgroundService> logger;

        public DeliveryJobBackgroundService(IServiceScopeFactory scopeFactory, ILogger<DeliveryJobBackgroundService> logger)
        {
            this.scopeFactory = scopeFactory;
            this.logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            logger.LogInformation("NexaNotify DeliveryJobBackgroundService started.");
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var processor = scope.ServiceProvider.GetRequiredService<DeliveryProcessingService>();
                    var processed = await processor.ProcessDueJobsAsync(25, stoppingToken);
                    if (processed > 0)
                        logger.LogInformation("Executed {Count} NexaNotify delivery job(s).", processed);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error while executing NexaNotify delivery jobs.");
                }

                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }
}
