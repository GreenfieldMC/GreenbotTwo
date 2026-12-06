using System.Net;
using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using NetCord;
using NetCord.Services.ApplicationCommands;

namespace GreenbotTwo.NetCordSupport.TypeReaders;

/// <summary>
/// Reads a redblock project key and resolves it to a <see cref="Models.GreenfieldApi.RedblockProject"/> via the API.
/// </summary>
public class RedblockProjectTypeReader<TContext> : SlashCommandTypeReader<TContext> where TContext : IApplicationCommandContext
{
    public override async ValueTask<SlashCommandTypeReaderResult> ReadAsync(string value, TContext context, SlashCommandParameter<TContext> parameter, ApplicationCommandServiceConfiguration<TContext> configuration, IServiceProvider? serviceProvider)
    {
        var projectKey = value.Trim();
        if (string.IsNullOrEmpty(projectKey) || !projectKey.All(char.IsAsciiLetterOrDigit))
            return SlashCommandTypeReaderResult.Fail("Invalid project key. Project keys only contain letters and numbers.");

        var gfApiService = serviceProvider?.GetRequiredService<IGreenfieldApiService>() ?? throw new InvalidOperationException(nameof(IGreenfieldApiService) + " service is not available.");
        var projectResult = await gfApiService.GetRedblockProjectByKey(projectKey);

        if (projectResult.TryGetDataNonNull(out var project))
            return SlashCommandTypeReaderResult.Success(project);

        return projectResult.StatusCode == HttpStatusCode.NotFound
            ? SlashCommandTypeReaderResult.Fail($"No redblock project was found with the key `{projectKey}`.")
            : SlashCommandTypeReaderResult.Fail("Unable to look up the redblock project right now. Please try again later.");
    }

    public override ApplicationCommandOptionType Type => ApplicationCommandOptionType.String;
}
