using System.Net;
using GreenbotTwo.Configuration.Models;
using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GreenbotTwo.Services.Outbox;

/// <summary>
/// Polls the api's outbox for the message types of the registered <see cref="IOutboxMessageHandler"/>s and hands each
/// message to its handler. Messages are removed from the outbox when taken, so a failed handler does not retry them.
/// </summary>
public class OutboxPollingService(IServiceScopeFactory scopeFactory, IOptionsMonitor<OutboxSettings> settings, ILogger<OutboxPollingService> logger) : BackgroundService
{
    private const int BatchSize = 100;
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromSeconds(60);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var failures = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            var interval = TimeSpan.FromSeconds(Math.Max(1, settings.CurrentValue.PollIntervalSeconds));
            TimeSpan delay;

            try
            {
                var outcome = await PollOnce(stoppingToken);
                failures = outcome == PollOutcome.Failed ? failures + 1 : 0;

                delay = outcome switch
                {
                    // a full batch means more are probably waiting, so go again right away
                    PollOutcome.FullBatch => TimeSpan.Zero,
                    // back off while the api is unreachable or refusing, doubling up to a minute
                    PollOutcome.Failed => TimeSpan.FromTicks(Math.Min(MaxBackoff.Ticks, interval.Ticks * (1L << Math.Min(failures, 10)))),
                    _ => interval
                };
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unexpected error while polling the outbox");
                failures++;
                delay = MaxBackoff;
            }

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task<PollOutcome> PollOnce(CancellationToken stoppingToken)
    {
        using var scope = scopeFactory.CreateScope();
        var handlers = scope.ServiceProvider.GetServices<IOutboxMessageHandler>()
            .GroupBy(h => h.Type, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        if (handlers.Count == 0) return PollOutcome.Idle;

        var apiService = scope.ServiceProvider.GetRequiredService<IGreenfieldApiService>();
        var result = await apiService.TakeOutboxMessages(handlers.Keys.ToList(), BatchSize);

        if (!result.TryGetDataNonNull(out var messages))
        {
            if (result.StatusCode == HttpStatusCode.Forbidden)
                logger.LogError("The api refused to hand over outbox messages; the bot's api client is missing an outbox role. {Error}", result.ErrorMessage);
            else
                logger.LogWarning("Failed to poll the outbox ({StatusCode}): {Error}", result.StatusCode, result.ErrorMessage);
            return PollOutcome.Failed;
        }

        if (messages.Count > 0)
            logger.LogInformation("Processing {Count} outbox message{Plural}", messages.Count, messages.Count == 1 ? "" : "s");

        foreach (var message in messages)
        {
            if (!handlers.TryGetValue(message.Type, out var typeHandlers))
            {
                logger.LogWarning("Took outbox message #{Id} of type {Type}, but nothing handles that type", message.Id, message.Type);
                continue;
            }

            foreach (var handler in typeHandlers)
            {
                try
                {
                    await handler.Handle(message, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "{Handler} failed to handle outbox message #{Id} ({Type})", handler.GetType().Name, message.Id, message.Type);
                }
            }
        }

        return messages.Count >= BatchSize ? PollOutcome.FullBatch : PollOutcome.Done;
    }

    private enum PollOutcome
    {
        Idle,
        Done,
        FullBatch,
        Failed
    }
}
