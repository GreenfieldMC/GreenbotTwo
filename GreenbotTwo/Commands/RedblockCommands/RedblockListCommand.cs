using System.Net;
using GreenbotTwo.Embeds;
using GreenbotTwo.Extensions;
using GreenbotTwo.Models.GreenfieldApi;
using GreenbotTwo.NetCordSupport.AutocompleteProviders;
using GreenbotTwo.NetCordSupport.TypeReaders;
using GreenbotTwo.Services;
using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.Logging;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;

namespace GreenbotTwo.Commands.RedblockCommands;

[SlashCommand("redblock", "Redblock commands")]
public class RedblockListCommand(IRedblockSearchService searchService, IRedblockInfoService infoService, ILogger<IApplicationCommandContext> commandLogger) : ApplicationCommandModule<ApplicationCommandContext>
{
    [SubSlashCommand("info", "Show everything about a redblock.")]
    public async Task Info(
        [SlashCommandParameter(Name = "redblock", Description = "The redblock key, e.g. PROJECT-12.", TypeReaderType = typeof(RedblockTypeReader<ApplicationCommandContext>))] Redblock redblock)
    {
        commandLogger.LogCommandExecution(Context, $"info redblock: {redblock.Key}");
        await Context.Interaction.SendNotifyLoadingResponse(MessageFlags.Ephemeral);

        var info = await infoService.RenderInfo(redblock);
        await Context.Interaction.ModifyResponse(embeds: null, components: [info], flags: MessageFlags.Ephemeral | MessageFlags.IsComponentsV2);
    }

    [SubSlashCommand("search", "Build a custom redblock search.")]
    public async Task Search(
        [SlashCommandParameter(Name = "project", Description = "Which project to search.", TypeReaderType = typeof(RedblockProjectTypeReader<ApplicationCommandContext>), AutocompleteProviderType = typeof(RedblockProjectAutocompleteProvider))] RedblockProject project)
    {
        commandLogger.LogCommandExecution(Context, $"search project: {project.ProjectKey}");
        await Context.Interaction.SendNotifyLoadingResponse(MessageFlags.Ephemeral);

        var builder = searchService.Start(project);
        await Context.Interaction.ModifyResponse(embeds: null, components: [builder], flags: MessageFlags.Ephemeral | MessageFlags.IsComponentsV2);
    }

    /// <summary>
    /// The statuses listed when none are given.
    /// </summary>
    private static readonly IReadOnlyList<string> DefaultStatuses = ["Incomplete", "Pending"];

    private static readonly EmbedProperties NoLinkedAccountEmbed = GenericEmbeds.UserError("Redblock Service",
        "You do not have a Minecraft account linked to your Discord account. Link one with `/accounts show` first.");
    private static readonly EmbedProperties FailedToFetchUsersEmbed = GenericEmbeds.InternalError("Redblock Service",
        "An error occurred while looking up your linked accounts. Please try again later.");

    [SubSlashCommand("list", "List redblocks.")]
    public class ListCommands(IGreenfieldApiService apiService, IRedblockListService listService, ILogger<IApplicationCommandContext> commandLogger) : ApplicationCommandModule<ApplicationCommandContext>
    {
        [SubSlashCommand("mine", "List the redblocks assigned to you.")]
        public async Task ListMine(
            [SlashCommandParameter(Name = "project", Description = "Which project to search.", TypeReaderType = typeof(RedblockProjectTypeReader<ApplicationCommandContext>), AutocompleteProviderType = typeof(RedblockProjectAutocompleteProvider))] RedblockProject project,
            [SlashCommandParameter(Name = "status", Description = "Which status(es) to list, separated by commas. Defaults to incomplete,pending.", TypeReaderType = typeof(RedblockStatusListTypeReader<ApplicationCommandContext>), AutocompleteProviderType = typeof(RedblockStatusAutocompleteProvider))] List<string>? statusList = null)
        {
            commandLogger.LogCommandExecution(Context, $"list mine project: {project.ProjectKey} status: {FormatStatuses(statusList)}");
            await Context.Interaction.SendNotifyLoadingResponse(MessageFlags.Ephemeral);

            var connectionResult = await apiService.GetUsersConnectedToDiscordAccount(Context.User.Id);
            if (!connectionResult.TryGetData(out var connection) && connectionResult.StatusCode != HttpStatusCode.NotFound)
            {
                commandLogger.LogInteractionDebug(Context, $"Failed to fetch users for {Context.User.Username} ({Context.User.Id}). Status code: {connectionResult.StatusCode}, Error: {connectionResult.ErrorMessage}");
                await Context.Interaction.ModifyResponse([FailedToFetchUsersEmbed]);
                return;
            }

            var users = connection?.Users ?? [];
            if (users.Count == 0)
            {
                await Context.Interaction.ModifyResponse([NoLinkedAccountEmbed]);
                return;
            }

            var query = BuildQuery(
                project,
                statusList,
                UserAssignmentFilter.AssignedToAny(users.Select(u => u.UserId)),
                string.Join(", ", users.Select(u => RedblockFormatting.Username(u.Username))));

            await SendList(query);
        }

        [SubSlashCommand("unassigned", "List the redblocks that are not assigned to anyone.")]
        public async Task ListUnassigned(
            [SlashCommandParameter(Name = "project", Description = "Which project to search.", TypeReaderType = typeof(RedblockProjectTypeReader<ApplicationCommandContext>), AutocompleteProviderType = typeof(RedblockProjectAutocompleteProvider))] RedblockProject project,
            [SlashCommandParameter(Name = "status", Description = "Which status(es) to list, separated by commas. Defaults to incomplete,pending.", TypeReaderType = typeof(RedblockStatusListTypeReader<ApplicationCommandContext>), AutocompleteProviderType = typeof(RedblockStatusAutocompleteProvider))] List<string>? statusList = null)
        {
            commandLogger.LogCommandExecution(Context, $"list unassigned project: {project.ProjectKey} status: {FormatStatuses(statusList)}");
            await Context.Interaction.SendNotifyLoadingResponse(MessageFlags.Ephemeral);

            var query = BuildQuery(project, statusList, UserAssignmentFilter.Unassigned(), "nobody");
            await SendList(query);
        }

        private async Task SendList(RedblockListQuery query)
        {
            var container = await listService.ShowQuery(query);
            await Context.Interaction.ModifyResponse(embeds: null, components: [container], flags: MessageFlags.Ephemeral | MessageFlags.IsComponentsV2);
        }
    }

    /// <summary>
    /// Builds a list query for the given project, statuses and user assignment filter. Real statuses and "deleted" go
    /// in separate filter groups, since a redblock is either deleted or has one of the statuses.
    /// </summary>
    private static RedblockListQuery BuildQuery(RedblockProject project, List<string>? statusList, UserAssignmentFilter userFilter, string assignedToDescription)
    {
        var selected = statusList is { Count: > 0 } ? statusList : [..DefaultStatuses];
        var statuses = selected.Where(s => s != RedblockStatuses.Deleted).ToList();
        var includeDeleted = selected.Contains(RedblockStatuses.Deleted);

        var filterGroups = new List<FilterGroup>();
        if (statuses.Count > 0)
        {
            filterGroups.Add(new FilterGroup
            {
                StatusFilter = StatusFilter.AnyOf(statuses),
                DeletionFilter = DeletionFilter.NotDeleted(),
                UserAssignmentFilter = userFilter
            });
        }

        if (includeDeleted)
        {
            filterGroups.Add(new FilterGroup
            {
                DeletionFilter = DeletionFilter.DeletedOnly(),
                UserAssignmentFilter = userFilter
            });
        }

        return new RedblockListQuery
        {
            ProjectKey = project.ProjectKey,
            FilterGroups = filterGroups,
            Description =
            [
                new("Project", $"{project.ProjectName} ({project.ProjectKey})"),
                new("Assigned to", assignedToDescription),
                new("Status", FormatStatuses(selected))
            ]
        };
    }

    private static string FormatStatuses(List<string>? statuses) =>
        statuses is { Count: > 0 } ? string.Join(", ", statuses.Select(s => s.ToLowerInvariant())) : "(default)";
}
