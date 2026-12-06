using GreenbotTwo.Configuration.Models;

namespace GreenbotTwo.Services;

/// <summary>
/// Formatting shared by the redblock list and info displays.
/// </summary>
public static class RedblockFormatting
{
    /// <summary>
    /// The icon for a redblock's state: deleted wins over its status.
    /// </summary>
    public static string StatusIcon(string status, bool deleted)
    {
        if (deleted) return "❌";
        return status.ToLowerInvariant() switch
        {
            "incomplete" => "🟥",
            "pending" => "🟨",
            "approved" => "✅",
            _ => "❔"
        };
    }

    /// <summary>
    /// A Minecraft username with markdown characters escaped, so e.g. "a_b_c" isn't shown in italics.
    /// </summary>
    public static string Username(string username) => EscapeMarkdown(username);

    /// <summary>
    /// Escapes every character Discord could treat as formatting (bold, headings, lists, quotes, links, mentions, ...),
    /// so user-written text such as a redblock's message is shown exactly as written. Discord hides the backslashes.
    /// </summary>
    public static string EscapeMarkdown(string text) =>
        System.Text.RegularExpressions.Regex.Replace(text, @"([\\`*_~|>#+\-.!\[\](){}<@:])", @"\$1");

    /// <summary>
    /// Coordinates, linked to the project's dynmap when one is configured.
    /// </summary>
    public static string Location(RedblockSettings settings, string projectKey, long x, long y, long z)
    {
        var coordinates = $"{x}, {y}, {z}";
        var url = settings.GetDynmapUrl(projectKey, x, y, z);
        return url is null ? $"`{coordinates}`" : $"[{coordinates}](<{url}>)";
    }

    /// <summary>
    /// A Discord timestamp showing the full date and how long ago it was.
    /// </summary>
    public static string Timestamp(DateTime dateTime)
    {
        var unix = Unix(dateTime);
        return $"<t:{unix}:f> (<t:{unix}:R>)";
    }

    /// <summary>
    /// Unix seconds of an API time. API times without a kind are UTC.
    /// </summary>
    public static long Unix(DateTime dateTime) =>
        new DateTimeOffset(DateTime.SpecifyKind(dateTime, dateTime.Kind == DateTimeKind.Unspecified ? DateTimeKind.Utc : dateTime.Kind)).ToUnixTimeSeconds();
}
