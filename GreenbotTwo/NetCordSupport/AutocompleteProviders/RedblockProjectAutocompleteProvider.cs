using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;

namespace GreenbotTwo.NetCordSupport.AutocompleteProviders;

public class RedblockProjectAutocompleteProvider(IGreenfieldApiService apiService) : IAutocompleteProvider<AutocompleteInteractionContext>
{
    
    private static readonly MemoryCache ProjectCache = new(new MemoryCacheOptions());
    private const string CacheKey = "redblock_projects";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);
    
    public async ValueTask<IEnumerable<ApplicationCommandOptionChoiceProperties>?> GetChoicesAsync(ApplicationCommandInteractionDataOption option, AutocompleteInteractionContext context)
    {
        var projects = await GetCachedProjectsAsync(apiService);
        var input = option.Value ?? string.Empty;
        
        return projects
            .Where(p => p.Key.Contains(input, StringComparison.OrdinalIgnoreCase) || p.Value.Contains(input, StringComparison.OrdinalIgnoreCase))
            .Select(p => new ApplicationCommandOptionChoiceProperties(p.Value, p.Key))
            .Take(25);
    }

    private static async Task<Dictionary<string, string>> GetCachedProjectsAsync(IGreenfieldApiService apiService)
    {
        if (ProjectCache.TryGetValue(CacheKey, out Dictionary<string, string>? projects))
            return projects ?? throw new InvalidOperationException();
        
        var result = await apiService.GetRedblockProjects();
        if (!result.TryGetDataNonNull(out var projectList))
        {
            throw new Exception($"Failed to fetch Redblock projects. Status code: {result.StatusCode}, Error: {result.ErrorMessage}");
        }

        projects = projectList.ToDictionary(p => p.ProjectKey, p => p.ProjectName);

        ProjectCache.Set(CacheKey, projects, CacheDuration);

        return projects ?? throw new InvalidOperationException();
    }
    
}