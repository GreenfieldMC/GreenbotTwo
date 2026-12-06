using GreenbotTwo.Models.GreenfieldApi;
using NetCord;
using NetCord.Services.ApplicationCommands;

namespace GreenbotTwo.NetCordSupport.TypeReaders;

/// <summary>
/// Reads a comma separated list of redblock statuses (incomplete, pending, approved, deleted), ignoring case, into a
/// distinct <see cref="List{T}"/> of strings. Statuses come back in their API casing (e.g. "Incomplete");
/// deleted comes back as <see cref="RedblockStatuses.Deleted"/>. Mirrors the plugin's StatusListArgument.
/// </summary>
public class RedblockStatusListTypeReader<TContext> : SlashCommandTypeReader<TContext> where TContext : IApplicationCommandContext
{
    public override ValueTask<SlashCommandTypeReaderResult> ReadAsync(string value, TContext context, SlashCommandParameter<TContext> parameter, ApplicationCommandServiceConfiguration<TContext> configuration, IServiceProvider? serviceProvider)
    {
        var statuses = new List<string>();

        foreach (var segment in value.Split(RedblockStatuses.Delimiter, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var status = segment.Equals(RedblockStatuses.Deleted, StringComparison.OrdinalIgnoreCase)
                ? RedblockStatuses.Deleted
                : RedblockStatuses.Statuses.FirstOrDefault(s => s.Equals(segment, StringComparison.OrdinalIgnoreCase));
            if (status is null)
                return ValueTask.FromResult(SlashCommandTypeReaderResult.Fail($"Unknown status `{segment}`. Expected one of {string.Join(", ", RedblockStatuses.AcceptedValues)}."));

            if (!statuses.Contains(status))
                statuses.Add(status);
        }

        return ValueTask.FromResult(SlashCommandTypeReaderResult.Success(statuses));
    }

    public override ApplicationCommandOptionType Type => ApplicationCommandOptionType.String;
}
