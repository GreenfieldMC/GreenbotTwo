using GreenbotTwo.Embeds;
using GreenbotTwo.Extensions;
using GreenbotTwo.Services.Interfaces;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ComponentInteractions;

namespace GreenbotTwo.Interactions.Redblocks;

/// <summary>
/// Handles the buttons on a /redblock search builder.
/// </summary>
public class RedblockSearchInteractions(IRedblockSearchService searchService, IRedblockListService listService) : ComponentInteractionModule<ButtonInteractionContext>
{
    private static readonly EmbedProperties ExpiredEmbed = GenericEmbeds.UserError("Redblock Search",
        "This search has expired. Please run `/redblock search` again.");

    [ComponentInteraction(IRedblockSearchService.EditButtonId)]
    public InteractionCallbackProperties Edit(string formId, string part)
    {
        var modal = searchService.GetEditModal(formId, part);
        return modal is null
            ? InteractionCallback.Message(new InteractionMessageProperties().WithEmbeds([ExpiredEmbed]).WithFlags(MessageFlags.Ephemeral))
            : InteractionCallback.Modal(modal);
    }

    [ComponentInteraction(IRedblockSearchService.ResetButtonId)]
    public async Task Reset(string formId)
    {
        await Context.Interaction.SendModifyLaterResponse();
        searchService.Reset(formId);
        await Context.Interaction.ModifyResponse(components: [searchService.RenderBuilder(formId)]);
    }

    [ComponentInteraction(IRedblockSearchService.RunButtonId)]
    public async Task Run(string formId)
    {
        // results go in a new message so the builder stays open for changing and re-running the search
        await Context.Interaction.SendNotifyLoadingResponse(MessageFlags.Ephemeral);

        var query = searchService.ToListQuery(formId);
        if (query is null)
        {
            await Context.Interaction.ModifyResponse([ExpiredEmbed]);
            return;
        }

        var results = await listService.ShowQuery(query);
        await Context.Interaction.ModifyResponse(embeds: null, components: [results], flags: MessageFlags.Ephemeral | MessageFlags.IsComponentsV2);
    }
}

/// <summary>
/// Handles the edit modals of a /redblock search builder.
/// </summary>
public class RedblockSearchModalInteractions(IRedblockSearchService searchService) : ComponentInteractionModule<ModalInteractionContext>
{
    [ComponentInteraction(IRedblockSearchService.EditModalId)]
    public async Task ApplyEdit(string formId, string part)
    {
        var result = await searchService.ApplyEdit(formId, part, Context.Components);
        if (!result.IsSuccessful)
        {
            await Context.Interaction.SendResponse([GenericEmbeds.UserError("Redblock Search", result.ErrorMessage ?? "That edit could not be applied.")], MessageFlags.Ephemeral);
            return;
        }

        // the modal was opened from the builder message, so this edits the builder in place
        await Context.Interaction.SendModifyLaterResponse();
        await Context.Interaction.ModifyResponse(components: [searchService.RenderBuilder(formId)]);
    }
}
