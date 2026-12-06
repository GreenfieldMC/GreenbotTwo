using System.Text;
using GreenbotTwo.Configuration.Models;
using GreenbotTwo.Embeds;
using GreenbotTwo.Models.GreenfieldApi;
using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetCord;
using NetCord.Rest;

namespace GreenbotTwo.Services;

public class RedblockListService(IGreenfieldApiService apiService, IOptionsMonitor<RedblockSettings> redblockSettings, ILogger<RedblockListService> logger) : IRedblockListService
{
    // private const string Title = "## Redblocks";

    private const int MaxMessageLength = 100;
    private static readonly TimeSpan QueryLifetime = TimeSpan.FromMinutes(15);

    private static int PageSizeOf(RedblockListQuery query) => Math.Clamp(query.PageSize, 1, RedblockListQuery.MaxPageSize);

    private static readonly MemoryCache QueryCache = new(new MemoryCacheOptions());

    /// <inheritdoc />
    public Task<ComponentContainerProperties> ShowQuery(RedblockListQuery query)
    {
        var queryId = Guid.NewGuid().ToString("N");
        QueryCache.Set(queryId, query, new MemoryCacheEntryOptions { SlidingExpiration = QueryLifetime });
        return Render(queryId, query, 1);
    }

    /// <inheritdoc />
    public Task<ComponentContainerProperties> ShowPage(string queryId, int page)
    {
        return QueryCache.TryGetValue(queryId, out RedblockListQuery? query) && query is not null
            ? Render(queryId, query, page)
            : Task.FromResult(ErrorMessage("This list has expired. Please run the command again."));
    }

    private async Task<ComponentContainerProperties> Render(string queryId, RedblockListQuery query, int page)
    {
        var pageResult = await SearchProject(query.ProjectKey, query, page);

        if (pageResult is null)
            return ErrorMessage("An error occurred while searching for redblocks. Please try again later.");

        var (redblocks, totalResults) = pageResult.Value;
        var pageSize = PageSizeOf(query);
        var totalPages = (int)Math.Max(1, (totalResults + pageSize - 1) / pageSize);
        page = Math.Clamp(page, 1, totalPages);

        var header = new StringBuilder("### Redblock Service").AppendLine();
        foreach (var (label, value) in query.Description)
            header.AppendLine($"**{label}:** {value}");
        header.AppendLine($"-# {totalResults} result{(totalResults == 1 ? "" : "s")}");

        var components = new List<IComponentContainerComponentProperties>
        {
            new TextDisplayProperties(header.ToString().TrimEnd()),
            new ComponentSeparatorProperties()
        };

        if (redblocks.Count == 0)
        {
            components.Add(new TextDisplayProperties("*No redblocks matched this search.*"));
            return new ComponentContainerProperties(components).WithAccentColor(ColorHelpers.Info);
        }

        components.AddRange(redblocks.Select(r => RedblockSection(query.ProjectKey, r)));
        components.Add(new ComponentSeparatorProperties());
        // Discord allows at most 40 components per message. A page of 10 uses all 40: container, header, 2 separators,
        // 10 sections (section + text + button each), and the action row with its 5 buttons. Each redblock fewer frees 3.
        // always shown so the layout doesn't change with the number of results; disabled when there is nowhere to go
        components.Add(new ActionRowProperties([
            PageButton(queryId, 1, "first", "|<--", page <= 1),
            PageButton(queryId, page - 1, "prev", "<-", page <= 1),
            // opens a "go to page" modal; nothing to pick when there is only one page
            new ButtonProperties($"{IRedblockListService.GoToPageButtonId}:{queryId}:{totalPages}", $"{page} / {totalPages}", ButtonStyle.Secondary).WithDisabled(totalPages <= 1),
            PageButton(queryId, page + 1, "next", "->", page >= totalPages),
            PageButton(queryId, totalPages, "last", "-->|", page >= totalPages)
        ]));

        return new ComponentContainerProperties(components).WithAccentColor(ColorHelpers.Info);
    }

    /// <summary>
    /// A button that goes to a page. The slot name keeps custom IDs unique when two buttons go to the same page
    /// (e.g. first and previous on page 2), since Discord rejects duplicate custom IDs in one message.
    /// </summary>
    private static ButtonProperties PageButton(string queryId, int targetPage, string slot, string label, bool disabled)
    {
        return new ButtonProperties($"{IRedblockListService.PageButtonId}:{queryId}:{targetPage}:{slot}", label, ButtonStyle.Secondary)
            .WithDisabled(disabled);
    }

    /// <summary>
    /// One redblock: its status icon, key and location, its message underneath, and a view button on the side.
    /// </summary>
    private ComponentSectionProperties RedblockSection(string projectKey, SearchedRedblockResult redblock) =>
        RedblockSection(projectKey, redblock.Key, redblock.Message, redblock.Status, redblock.DeletedOn is not null, redblock.X, redblock.Y, redblock.Z);

    /// <inheritdoc />
    public ComponentSectionProperties RenderItem(Redblock redblock) =>
        RedblockSection(redblock.Project.ProjectKey, redblock.Key, redblock.Message, redblock.CurrentStatus?.Status ?? "", redblock.DeletedOn is not null, redblock.X, redblock.Y, redblock.Z);

    private ComponentSectionProperties RedblockSection(string projectKey, string key, string message, string status, bool deleted, long x, long y, long z)
    {
        message = message.ReplaceLineEndings(" ").Trim();
        if (message.Length > MaxMessageLength)
            message = message[..(MaxMessageLength - 3)] + "...";
        message = message.Length == 0 ? "*No message*" : RedblockFormatting.EscapeMarkdown(message);

        var viewButton = new ButtonProperties($"{IRedblockListService.ViewButtonId}:{key}", "View", ButtonStyle.Secondary);
        return new ComponentSectionProperties(viewButton).WithComponents([
            new TextDisplayProperties($"{RedblockFormatting.StatusIcon(status, deleted)} **{key}** · {RedblockFormatting.Location(redblockSettings.CurrentValue, projectKey, x, y, z)}\n-# {message}")
        ]);
    }

    private static ComponentContainerProperties ErrorMessage(string message)
    {
        return new ComponentContainerProperties([
            new TextDisplayProperties($"{message}")
        ]).WithAccentColor(ColorHelpers.Failure);
    }

    /// <summary>
    /// Gets one page of results from a single project.
    /// </summary>
    private async Task<(List<SearchedRedblockResult> Redblocks, long TotalResults)?> SearchProject(string projectKey, RedblockListQuery query, int page)
    {
        var pageSize = PageSizeOf(query);
        var result = await Search(projectKey, query, Math.Max(page, 1), pageSize);
        if (result is null) return null;

        // the requested page may be past the end if results changed since the last page was shown
        var totalPages = (int)Math.Max(1, (result.TotalResults + pageSize - 1) / pageSize);
        if (page > totalPages && result.TotalResults > 0)
            result = await Search(projectKey, query, totalPages, pageSize);

        return result is null ? null : (result.Results, result.TotalResults);
    }

    private async Task<RedblockSearchResult?> Search(string projectKey, RedblockListQuery query, long page, int resultsPerPage)
    {
        var result = await apiService.SearchRedblocks(projectKey, new RedblockSearchRequest
        {
            FilterGroups = query.FilterGroups,
            // incomplete first, then pending, approved, and deleted last; ordered by the API so it holds across pages
            OrderBy = "status",
            ResultsPerPage = resultsPerPage,
            CurrentPage = page
        });

        if (result.TryGetDataNonNull(out var searchResult))
            return searchResult;

        logger.LogWarning("Failed to search redblocks in project {ProjectKey}. Status code: {StatusCode}, Error: {Error}", projectKey, result.StatusCode, result.ErrorMessage);
        return null;
    }
}
