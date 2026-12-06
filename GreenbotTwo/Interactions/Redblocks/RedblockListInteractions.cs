using GreenbotTwo.Embeds;
using GreenbotTwo.Extensions;
using GreenbotTwo.Services.Interfaces;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ComponentInteractions;

namespace GreenbotTwo.Interactions.Redblocks;

/// <summary>
/// Handles the page buttons on a redblock list.
/// </summary>
public class RedblockListInteractions(IRedblockListService listService, IRedblockInfoService infoService, IGreenfieldApiService apiService) : ComponentInteractionModule<ButtonInteractionContext>
{
    public const string GoToPageInputId = "page";

    /// <summary>
    /// The View button next to each redblock: shows its info in a new message so the list stays as it was.
    /// </summary>
    [ComponentInteraction(IRedblockListService.ViewButtonId)]
    public async Task ViewRedblock(string redblockKey)
    {
        await Context.Interaction.SendNotifyLoadingResponse(MessageFlags.Ephemeral);

        var redblockResult = await apiService.GetRedblockByKey(redblockKey);
        if (!redblockResult.TryGetDataNonNull(out var redblock))
        {
            var message = redblockResult.StatusCode == System.Net.HttpStatusCode.NotFound
                ? $"Redblock `{redblockKey}` no longer exists."
                : "Unable to look up the redblock right now. Please try again later.";
            await Context.Interaction.ModifyResponse([GenericEmbeds.UserError("Redblocks", message)]);
            return;
        }

        var info = await infoService.RenderInfo(redblock);
        await Context.Interaction.ModifyResponse(embeds: null, components: [info], flags: MessageFlags.Ephemeral | MessageFlags.IsComponentsV2);
    }

    [ComponentInteraction(IRedblockListService.PageButtonId)]
    public async Task ChangePage(string queryId, int page, string slot)
    {
        await Context.Interaction.SendModifyLaterResponse();
        var container = await listService.ShowPage(queryId, page);
        await Context.Interaction.ModifyResponse(components: [container]);
    }

    [ComponentInteraction(IRedblockListService.GoToPageButtonId)]
    public InteractionCallbackProperties OpenGoToPageModal(string queryId, int totalPages)
    {
        var modal = new ModalProperties($"{IRedblockListService.GoToPageButtonId}:{queryId}:{totalPages}", "Go to page")
            .WithComponents([
                new LabelProperties($"Page (1 - {totalPages})",
                    new TextInputProperties(GoToPageInputId, TextInputStyle.Short)
                        .WithRequired()
                        .WithMinLength(1)
                        .WithMaxLength(totalPages.ToString().Length)
                        .WithPlaceholder($"1 - {totalPages}"))
            ]);

        return InteractionCallback.Modal(modal);
    }
}

/// <summary>
/// Handles the go-to-page modal of a redblock list.
/// </summary>
public class RedblockListModalInteractions(IRedblockListService listService) : ComponentInteractionModule<ModalInteractionContext>
{
    [ComponentInteraction(IRedblockListService.GoToPageButtonId)]
    public async Task GoToPage(string queryId, int totalPages)
    {
        var input = Context.Components.FromLabel<TextInput>(RedblockListInteractions.GoToPageInputId)?.Value?.Trim();
        if (!int.TryParse(input, out var page) || page < 1 || page > totalPages)
        {
            await Context.Interaction.SendResponse(
                [GenericEmbeds.UserError("Redblocks", $"`{input}` is not a page. Enter a number from 1 to {totalPages}.")],
                MessageFlags.Ephemeral);
            return;
        }

        // the modal was opened from the list message, so this edits that message in place
        await Context.Interaction.SendModifyLaterResponse();
        var container = await listService.ShowPage(queryId, page);
        await Context.Interaction.ModifyResponse(components: [container]);
    }
}
