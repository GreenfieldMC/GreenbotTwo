using System.Net;
using System.Text.RegularExpressions;
using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using NetCord;
using NetCord.Services.ApplicationCommands;

namespace GreenbotTwo.NetCordSupport.TypeReaders;

/// <summary>
/// Reads a redblock key like <c>GFTEST-12</c> (any case) and resolves it to a <see cref="Models.GreenfieldApi.Redblock"/> via the API.
/// </summary>
public partial class RedblockTypeReader<TContext> : SlashCommandTypeReader<TContext> where TContext : IApplicationCommandContext
{
    [GeneratedRegex(@"^([A-Za-z0-9]+)-(\d+)$")]
    private static partial Regex RedblockKeyRegex();

    public override async ValueTask<SlashCommandTypeReaderResult> ReadAsync(string value, TContext context, SlashCommandParameter<TContext> parameter, ApplicationCommandServiceConfiguration<TContext> configuration, IServiceProvider? serviceProvider)
    {
        var match = RedblockKeyRegex().Match(value.Trim());
        if (!match.Success)
            return SlashCommandTypeReaderResult.Fail("Invalid redblock key. Redblock keys look like `PROJECT-12`.");

        var redblockKey = $"{match.Groups[1].Value.ToUpperInvariant()}-{match.Groups[2].Value}";

        var gfApiService = serviceProvider?.GetRequiredService<IGreenfieldApiService>() ?? throw new InvalidOperationException(nameof(IGreenfieldApiService) + " service is not available.");
        var redblockResult = await gfApiService.GetRedblockByKey(redblockKey);

        if (redblockResult.TryGetDataNonNull(out var redblock))
            return SlashCommandTypeReaderResult.Success(redblock);

        return redblockResult.StatusCode == HttpStatusCode.NotFound
            ? SlashCommandTypeReaderResult.Fail($"No redblock was found with the key `{redblockKey}`.")
            : SlashCommandTypeReaderResult.Fail("Unable to look up the redblock right now. Please try again later.");
    }

    public override ApplicationCommandOptionType Type => ApplicationCommandOptionType.String;
}
