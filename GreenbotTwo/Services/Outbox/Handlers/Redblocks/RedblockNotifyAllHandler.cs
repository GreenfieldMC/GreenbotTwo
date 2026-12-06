using System.Text.Json;
using GreenbotTwo.Models.GreenfieldApi;
using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.Logging;
using NetCord;
using NetCord.Rest;

namespace GreenbotTwo.Services.Outbox.Handlers.Redblocks;

/// <summary>
/// The data of a redblock.notifyall outbox message, e.g. <c>{ "projectKey": "GFTEST", "users": ["uuid"], "customMessage": "..." }</c>.
/// </summary>
/// <param name="ProjectKey">The project whose redblocks are listed.</param>
/// <param name="Users">The Minecraft UUIDs of the users to DM.</param>
/// <param name="CustomMessage">An optional note from the sender, shown in the list's header.</param>
public record RedblockNotifyAllData(string ProjectKey, List<Guid> Users, string? CustomMessage);

/// <summary>
/// DMs each user the list of their incomplete redblocks in a project, like <c>/redblock list mine</c>.
/// </summary>
public class RedblockNotifyAllHandler(
    IGreenfieldApiService apiService,
    RestClient restClient,
    IRedblockListService listService,
    ILogger<RedblockNotifyAllHandler> logger) : OutboxDmHandler(apiService, restClient, logger)
{

    public override string Type => "redblock.notifyall";

    public override async Task Handle(OutboxMessage message, CancellationToken cancellationToken)
    {
        var data = message.Data.Deserialize<RedblockNotifyAllData>(JsonSerializerOptions.Web);
        if (data is null || string.IsNullOrWhiteSpace(data.ProjectKey))
        {
            Logger.LogWarning("Outbox message #{Id} ({Type}) has no project key", message.Id, message.Type);
            return;
        }

        var projectResult = await ApiService.GetRedblockProjectByKey(data.ProjectKey);
        if (!projectResult.TryGetDataNonNull(out var project))
        {
            Logger.LogWarning("Outbox message #{Id} ({Type}): project {ProjectKey} could not be fetched ({StatusCode})", message.Id, message.Type, data.ProjectKey, projectResult.StatusCode);
            return;
        }

        foreach (var uuid in (data.Users ?? []).Distinct())
        {

            var userResult = await ApiService.GetUserByMinecraftUuid(uuid);
            if (!userResult.TryGetDataNonNull(out var user))
            {
                Logger.LogDebug("Outbox message #{Id} ({Type}): no Greenfield user for {Uuid}", message.Id, message.Type, uuid);
                continue;
            }

            var filterGroups = new List<FilterGroup>
            {
                new()
                {
                    StatusFilter = StatusFilter.AnyOf(["Incomplete"]),
                    DeletionFilter = DeletionFilter.NotDeleted(),
                    UserAssignmentFilter = UserAssignmentFilter.AssignedToAny([user.UserId])
                }
            };

            // skip users with nothing to do, rather than DMing them an empty list
            var countResult = await ApiService.SearchRedblocks(project.ProjectKey, new RedblockSearchRequest { FilterGroups = filterGroups, ResultsPerPage = 1, CurrentPage = 1 });
            if (!countResult.TryGetDataNonNull(out var count))
            {
                Logger.LogWarning("Outbox message #{Id} ({Type}): failed to search {User}'s redblocks ({StatusCode})", message.Id, message.Type, user.Username, countResult.StatusCode);
                continue;
            }
            if (count.TotalResults == 0)
                continue;

            var list = await listService.ShowQuery(new RedblockListQuery
            {
                ProjectKey = project.ProjectKey,
                FilterGroups = filterGroups,
                Description =
                [
                    new("Project", $"{project.ProjectName} ({project.ProjectKey})"),
                    new("Assigned to", RedblockFormatting.Username(user.Username)),
                    new("Status", "incomplete")
                ],
                // one redblock fewer than a full page frees 3 of the message's 40 components, for the heading above the list and the closing line
                PageSize = RedblockListQuery.MaxPageSize - 1
            });

            var heading = $"You have {count.TotalResults} incomplete redblock{(count.TotalResults == 1 ? "" : "s")} in project *{project.ProjectName}*";
            var dm = BuildDm(heading, data.CustomMessage, list);

            await SendToUser(user.UserId, dm, cancellationToken);
        }
    }
}
