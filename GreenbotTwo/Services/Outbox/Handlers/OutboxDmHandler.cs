using GreenbotTwo.Models.GreenfieldApi;
using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.Logging;
using NetCord.Rest;

namespace GreenbotTwo.Services.Outbox.Handlers;

/// <summary>
/// Base for outbox handlers that DM Greenfield users on Discord.
/// </summary>
public abstract class OutboxDmHandler(IGreenfieldApiService apiService, RestClient restClient, ILogger logger) : IOutboxMessageHandler
{
    private const int MaxCustomMessageLength = 1000;

    protected IGreenfieldApiService ApiService => apiService;
    protected ILogger Logger => logger;

    public abstract string Type { get; }

    public abstract Task Handle(OutboxMessage message, CancellationToken cancellationToken);

    /// <summary>
    /// Sends the message to every Discord account linked to the Greenfield user. Users without a linked account, or with
    /// DMs closed, are logged and skipped.
    /// </summary>
    protected async Task SendToUser(long greenfieldUserId, MessageProperties message, CancellationToken cancellationToken)
    {
        var accountsResult = await apiService.GetDiscordAccountsForUser(greenfieldUserId);
        if (!accountsResult.TryGetDataNonNull(out var accounts) || accounts.Count == 0)
        {
            logger.LogDebug("Not DMing user {UserId} for a {Type} message: no linked Discord account ({Error})", greenfieldUserId, Type, accountsResult.ErrorMessage);
            return;
        }

        foreach (var account in accounts)
        {
            try
            {
                var dmChannel = await restClient.GetDMChannelAsync(account.DiscordSnowflake, cancellationToken: cancellationToken);
                await restClient.SendMessageAsync(dmChannel.Id, message, cancellationToken: cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogDebug(ex, "Failed to DM Discord user {DiscordId} (user {UserId}) for a {Type} message", account.DiscordSnowflake, greenfieldUserId, Type);
            }
        }
    }

    /// <summary>
    /// A custom note from the message's sender as a quote, or null when there is none.
    /// </summary>
    protected static string? CustomMessageText(string? customMessage)
    {
        var text = customMessage?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.Length > MaxCustomMessageLength) text = text[..(MaxCustomMessageLength - 3)] + "...";
        return $">>> {text}";
    }
}
