using System.Text.Json;
using GreenbotTwo.Models.GreenfieldApi;
using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.Logging;
using NetCord;
using NetCord.Rest;

namespace GreenbotTwo.Services.Outbox.Handlers.Redblocks;

/// <summary>
/// The data of a single-redblock outbox message, e.g. <c>{ "redblockKey": "GFTEST-12", "recipients": [1, 2], "customMessage": "..." }</c>.
/// </summary>
/// <param name="RedblockKey">The redblock's full key.</param>
/// <param name="Recipients">The Greenfield user ids to DM.</param>
/// <param name="CustomMessage">An optional note from the sender, shown under the heading.</param>
public record RedblockOutboxData(string RedblockKey, List<long> Recipients, string? CustomMessage);

/// <summary>
/// DMs the recipients a heading, an optional custom note, and the redblock's info. Subclasses set the type and heading.
/// </summary>
public abstract class SingleRedblockDmHandler(IGreenfieldApiService apiService, RestClient restClient, IRedblockInfoService infoService, ILogger logger)
    : OutboxDmHandler(apiService, restClient, logger)
{
    /// <summary>
    /// The line shown above the redblock's info, e.g. "You were assigned to **GFTEST-12**".
    /// </summary>
    protected abstract string Heading(Redblock redblock);

    public override async Task Handle(OutboxMessage message, CancellationToken cancellationToken)
    {
        var data = message.Data.Deserialize<RedblockOutboxData>(JsonSerializerOptions.Web);
        if (data is null || string.IsNullOrWhiteSpace(data.RedblockKey))
        {
            Logger.LogWarning("Outbox message #{Id} ({Type}) has no redblock key", message.Id, message.Type);
            return;
        }

        var redblockResult = await ApiService.GetRedblockByKey(data.RedblockKey);
        if (!redblockResult.TryGetDataNonNull(out var redblock))
        {
            Logger.LogWarning("Outbox message #{Id} ({Type}): redblock {RedblockKey} could not be fetched ({StatusCode})", message.Id, message.Type, data.RedblockKey, redblockResult.StatusCode);
            return;
        }

        var heading = Heading(redblock);
        var customMessage = CustomMessageText(data.CustomMessage);
        var info = await infoService.RenderInfo(redblock);

        var dm = new MessageProperties()
            .WithComponents([
                new TextDisplayProperties(customMessage is null ? heading : $"{heading}\n{customMessage}"),
                info
            ])
            .WithFlags(MessageFlags.IsComponentsV2)
            // the custom message comes from whoever published it, so nothing in it may ping anyone
            .WithAllowedMentions(AllowedMentionsProperties.None);

        foreach (var userId in (data.Recipients ?? []).Distinct())
            await SendToUser(userId, dm, cancellationToken);
    }
}
