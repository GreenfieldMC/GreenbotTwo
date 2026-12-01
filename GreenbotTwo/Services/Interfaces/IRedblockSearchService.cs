using GreenbotTwo.Models.GreenfieldApi;
using NetCord;
using NetCord.Rest;

namespace GreenbotTwo.Services.Interfaces;

/// <summary>
/// The /redblock search builder: a message showing the query being built, with a modal to edit each part of it.
/// Builder messages must be sent with <see cref="MessageFlags.IsComponentsV2"/>.
/// </summary>
public interface IRedblockSearchService
{
    /// <summary>Edit button of a part: <c>rb_search_edit:{formId}:{part}</c>. The modal it opens uses <see cref="EditModalId"/>.</summary>
    public const string EditButtonId = "rb_search_edit";

    /// <summary>Modal of a part: <c>rb_search_modal:{formId}:{part}</c>.</summary>
    public const string EditModalId = "rb_search_modal";

    /// <summary>Search button: <c>rb_search_run:{formId}</c>.</summary>
    public const string RunButtonId = "rb_search_run";

    /// <summary>Reset button: <c>rb_search_reset:{formId}</c>.</summary>
    public const string ResetButtonId = "rb_search_reset";

    /// <summary>
    /// Starts a new search in a project and renders its builder.
    /// </summary>
    ComponentContainerProperties Start(RedblockProject project);

    /// <summary>
    /// Renders the builder of a search, or an "expired" message when the search is gone.
    /// </summary>
    ComponentContainerProperties RenderBuilder(string formId);

    /// <summary>
    /// The modal to edit one part of a search, or null when the search has expired or the part is unknown.
    /// </summary>
    ModalProperties? GetEditModal(string formId, string part);

    /// <summary>
    /// Applies a submitted edit modal to a search. Fails with a message to show the user when the input is invalid
    /// or the search has expired; the search is left unchanged then.
    /// </summary>
    Task<Result> ApplyEdit(string formId, string part, IReadOnlyList<IModalComponent> components);

    /// <summary>
    /// Puts every part of a search back to its default. Returns false when the search has expired.
    /// </summary>
    bool Reset(string formId);

    /// <summary>
    /// The list query for a search, or null when the search has expired.
    /// </summary>
    RedblockListQuery? ToListQuery(string formId);
}
