namespace GreenbotTwo.Configuration.Models;

public class RedblockSettings
{
    /// <summary>
    /// Maps a redblock project key (matched ignoring case) to a dynmap link for that project's world.
    /// <c>{x}</c>, <c>{y}</c> and <c>{z}</c> in the link are replaced with the redblock's coordinates.
    /// Projects without a link show their coordinates without one.
    /// </summary>
    public Dictionary<string, string> DynmapUrls { get; init; } = [];

    /// <summary>
    /// Builds the dynmap link for a location in a project, or null when the project has no link.
    /// </summary>
    public string? GetDynmapUrl(string projectKey, long x, long y, long z)
    {
        var template = DynmapUrls.FirstOrDefault(p => p.Key.Equals(projectKey, StringComparison.OrdinalIgnoreCase)).Value;
        if (string.IsNullOrWhiteSpace(template))
            return null;

        return template
            .Replace("{x}", x.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("{y}", y.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("{z}", z.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
