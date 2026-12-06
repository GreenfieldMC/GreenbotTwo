using GreenbotTwo.Models.GreenfieldApi;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;

namespace GreenbotTwo.NetCordSupport.AutocompleteProviders;

/// <summary>
/// Autocomplete for a comma separated list of redblock statuses, mirroring the plugin's StatusListArgument.
/// Each suggestion is the full option value (previous selections plus the completed current segment), since Discord
/// replaces the whole option value with the chosen suggestion.
/// </summary>
public class RedblockStatusAutocompleteProvider : IAutocompleteProvider<AutocompleteInteractionContext>
{
    private static IReadOnlyList<string> Statuses => RedblockStatuses.AcceptedValues;
    private const char Delimiter = RedblockStatuses.Delimiter;

    public ValueTask<IEnumerable<ApplicationCommandOptionChoiceProperties>?> GetChoicesAsync(ApplicationCommandInteractionDataOption option, AutocompleteInteractionContext context)
    {
        var input = option.Value ?? string.Empty;
        var segments = input.Split(Delimiter).Select(s => s.Trim().ToLowerInvariant()).ToList();

        var currentToken = segments[^1];
        var selected = segments[..^1]
            .Where(s => Statuses.Contains(s))
            .Distinct()
            .ToList();

        var prefix = selected.Count == 0 ? string.Empty : string.Join(Delimiter, selected) + Delimiter;
        var remaining = Statuses.Where(s => !selected.Contains(s)).ToList();

        List<string> suggestions;
        if (remaining.Contains(currentToken))
        {
            // The current segment is already a complete status: offer it as-is, or with another status appended.
            var completed = prefix + currentToken;
            suggestions = [completed, ..remaining.Where(s => s != currentToken).Select(s => completed + Delimiter + s)];
        }
        else
        {
            suggestions = remaining
                .Where(s => s.StartsWith(currentToken, StringComparison.OrdinalIgnoreCase))
                .Select(s => prefix + s)
                .ToList();
        }

        IEnumerable<ApplicationCommandOptionChoiceProperties> choices = suggestions
            .Take(25)
            .Select(s => new ApplicationCommandOptionChoiceProperties(s, s));

        return ValueTask.FromResult<IEnumerable<ApplicationCommandOptionChoiceProperties>?>(choices);
    }

}
