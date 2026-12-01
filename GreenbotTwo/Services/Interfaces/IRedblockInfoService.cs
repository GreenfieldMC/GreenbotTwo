using GreenbotTwo.Models.GreenfieldApi;
using NetCord.Rest;

namespace GreenbotTwo.Services.Interfaces;

/// <summary>
/// Shows everything known about one redblock, as a components v2 container.
/// Messages showing it must be sent with <see cref="NetCord.MessageFlags.IsComponentsV2"/>.
/// </summary>
public interface IRedblockInfoService
{
    /// <summary>
    /// Renders the info display of a redblock, looking up the names of the users involved.
    /// </summary>
    Task<ComponentContainerProperties> RenderInfo(Redblock redblock);
}
