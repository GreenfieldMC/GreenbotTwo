using GreenbotTwo.Models.GreenfieldApi;
using NetCord.Rest;

namespace GreenbotTwo.Services.Interfaces;

/// <summary>
/// Shows the results of a redblock search in chat, one page at a time, as a components v2 container.
/// Messages showing it must be sent with <see cref="NetCord.MessageFlags.IsComponentsV2"/>.
/// </summary>
public interface IRedblockListService
{
    /// <summary>
    /// The custom ID prefix of the page buttons: <c>rb_list:{queryId}:{page}:{slot}</c>, where slot is first/prev/next/last.
    /// </summary>
    public const string PageButtonId = "rb_list";

    /// <summary>
    /// The custom ID prefix of the middle "page / total" button, which opens the go-to-page modal:
    /// <c>rb_list_goto:{queryId}:{totalPages}</c>. The modal it opens uses the same custom ID.
    /// </summary>
    public const string GoToPageButtonId = "rb_list_goto";

    /// <summary>
    /// The custom ID prefix of each redblock's view button: <c>rb_view:{redblockKey}</c>.
    /// </summary>
    public const string ViewButtonId = "rb_view";

    /// <summary>
    /// Stores the query so its page buttons can find it again, and renders its first page.
    /// </summary>
    /// <param name="query">The query to show.</param>
    /// <returns>The container to send.</returns>
    Task<ComponentContainerProperties> ShowQuery(RedblockListQuery query);

    /// <summary>
    /// Renders a page of a stored query.
    /// </summary>
    /// <param name="queryId">The ID the query was stored under.</param>
    /// <param name="page">The page to render, starting at 1.</param>
    /// <returns>The container to send.</returns>
    Task<ComponentContainerProperties> ShowPage(string queryId, int page);

    /// <summary>
    /// Renders one redblock the way a list row shows it: status icon, key, location, its message underneath, and a
    /// View button that opens its full info.
    /// </summary>
    /// <param name="redblock">The redblock to show.</param>
    /// <returns>The section, to put in a container or a message.</returns>
    ComponentSectionProperties RenderItem(Redblock redblock);
}
