using System.Text;
using GreenbotTwo.Configuration.Models;
using GreenbotTwo.Embeds;
using GreenbotTwo.Models.GreenfieldApi;
using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using NetCord.Rest;

namespace GreenbotTwo.Services;

public class RedblockInfoService(IGreenfieldApiService apiService, IOptionsMonitor<RedblockSettings> redblockSettings) : IRedblockInfoService
{
    private const int MaxMessageLength = 1500;
    private const int MaxHistoryEntries = 10;
    private const int MaxAssignmentsShown = 20;
    private const int MaxEntitiesShown = 5;

    // usernames rarely change; caching them keeps repeated info lookups from hitting the API for every user
    private static readonly MemoryCache UsernameCache = new(new MemoryCacheOptions());
    private static readonly TimeSpan UsernameLifetime = TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public async Task<ComponentContainerProperties> RenderInfo(Redblock redblock)
    {
        var usernames = await GetUsernames(UserIdsIn(redblock));
        string Name(long userId) => usernames.TryGetValue(userId, out var username) ? RedblockFormatting.Username(username) : $"User #{userId}";

        var deleted = redblock.DeletedOn is not null;
        var currentStatus = redblock.CurrentStatus;
        var icon = RedblockFormatting.StatusIcon(currentStatus?.Status ?? "", deleted);

        var components = new List<IComponentContainerComponentProperties>
        {
            new TextDisplayProperties($"### {icon} {redblock.Key}\n-# {redblock.Project.ProjectName} ({redblock.Project.ProjectKey})"),
            new ComponentSeparatorProperties(),
            new TextDisplayProperties(FormatMessage(redblock.Message)),
            new ComponentSeparatorProperties(),
            new TextDisplayProperties(FormatDetails(redblock, currentStatus, deleted, Name)),
            new ComponentSeparatorProperties(),
            new TextDisplayProperties(FormatAssignments(redblock, Name)),
            new ComponentSeparatorProperties(),
            new TextDisplayProperties(FormatHistory(redblock, Name))
        };

        if (redblock.Entities.Count > 0)
        {
            components.Add(new ComponentSeparatorProperties());
            components.Add(new TextDisplayProperties(FormatEntities(redblock.Entities)));
        }

        var accent = deleted ? ColorHelpers.Failure
            : currentStatus?.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase) == true ? ColorHelpers.Success
            : currentStatus?.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) == true ? ColorHelpers.Warning
            : ColorHelpers.Info;

        return new ComponentContainerProperties(components).WithAccentColor(accent);
    }

    private static string FormatMessage(string message)
    {
        message = message.Trim();
        if (message.Length == 0) return "*No message*";
        if (message.Length > MaxMessageLength) message = message[..(MaxMessageLength - 3)] + "...";
        return $">>> {message}";
    }

    private string FormatDetails(Redblock redblock, RedblockStatus? currentStatus, bool deleted, Func<long, string> name)
    {
        var text = new StringBuilder();

        text.AppendLine(currentStatus is null
            ? "**Status:** *none*"
            : $"**Status:** {currentStatus.Status}{(deleted ? " (deleted)" : "")} · set by {name(currentStatus.CreatedBy)} <t:{RedblockFormatting.Unix(currentStatus.CreatedOn)}:R>");
        text.AppendLine($"**Location:** {RedblockFormatting.Location(redblockSettings.CurrentValue, redblock.Project.ProjectKey, redblock.X, redblock.Y, redblock.Z)}");
        text.AppendLine($"**Created:** by {name(redblock.CreatedBy)} · {RedblockFormatting.Timestamp(redblock.CreatedOn)}");

        if (redblock.UpdatedOn is not null)
            text.AppendLine($"**Last updated:** by {(redblock.UpdatedBy is null ? "*unknown*" : name(redblock.UpdatedBy.Value))} · {RedblockFormatting.Timestamp(redblock.UpdatedOn.Value)}");

        if (redblock.DeletedOn is not null)
            text.AppendLine($"**Deleted:** by {(redblock.DeletedBy is null ? "*unknown*" : name(redblock.DeletedBy.Value))} · {RedblockFormatting.Timestamp(redblock.DeletedOn.Value)}");

        return text.ToString().TrimEnd();
    }

    private static string FormatAssignments(Redblock redblock, Func<long, string> name)
    {
        var text = new StringBuilder();

        text.AppendLine($"**Assigned users** ({redblock.UserAssignments.Count})");
        if (redblock.UserAssignments.Count == 0)
            text.AppendLine("*Nobody*");
        foreach (var assignment in redblock.UserAssignments.OrderBy(a => a.CreatedOn).Take(MaxAssignmentsShown))
            text.AppendLine($"- {name(assignment.AssignedTo)} · assigned by {name(assignment.CreatedBy)} <t:{RedblockFormatting.Unix(assignment.CreatedOn)}:R>");
        if (redblock.UserAssignments.Count > MaxAssignmentsShown)
            text.AppendLine($"-# and {redblock.UserAssignments.Count - MaxAssignmentsShown} more");

        text.AppendLine();
        text.AppendLine($"**Assigned roles** ({redblock.RoleAssignments.Count})");
        if (redblock.RoleAssignments.Count == 0)
            text.AppendLine("*None*");
        foreach (var assignment in redblock.RoleAssignments.OrderBy(a => a.CreatedOn).Take(MaxAssignmentsShown))
            text.AppendLine($"- {assignment.RoleName} · assigned by {name(assignment.CreatedBy)} <t:{RedblockFormatting.Unix(assignment.CreatedOn)}:R>");
        if (redblock.RoleAssignments.Count > MaxAssignmentsShown)
            text.AppendLine($"-# and {redblock.RoleAssignments.Count - MaxAssignmentsShown} more");

        return text.ToString().TrimEnd();
    }

    private static string FormatHistory(Redblock redblock, Func<long, string> name)
    {
        var text = new StringBuilder("**Status history**").AppendLine();
        if (redblock.Statuses.Count == 0)
            return text.Append("*No statuses*").ToString();

        foreach (var status in redblock.Statuses.OrderByDescending(s => s.CreatedOn).Take(MaxHistoryEntries))
            text.AppendLine($"- {RedblockFormatting.StatusIcon(status.Status, false)} {status.Status} · by {name(status.CreatedBy)} · {RedblockFormatting.Timestamp(status.CreatedOn)}");
        if (redblock.Statuses.Count > MaxHistoryEntries)
            text.AppendLine($"-# and {redblock.Statuses.Count - MaxHistoryEntries} older");

        return text.ToString().TrimEnd();
    }

    private static string FormatEntities(List<Guid> entities)
    {
        var text = new StringBuilder($"**Linked entities** ({entities.Count})").AppendLine();
        text.Append("-# ").AppendJoin(", ", entities.Take(MaxEntitiesShown).Select(e => $"`{e}`"));
        if (entities.Count > MaxEntitiesShown)
            text.Append($" and {entities.Count - MaxEntitiesShown} more");
        return text.ToString();
    }

    private static IEnumerable<long> UserIdsIn(Redblock redblock)
    {
        yield return redblock.CreatedBy;
        if (redblock.UpdatedBy is not null) yield return redblock.UpdatedBy.Value;
        if (redblock.DeletedBy is not null) yield return redblock.DeletedBy.Value;
        foreach (var status in redblock.Statuses) yield return status.CreatedBy;
        foreach (var assignment in redblock.UserAssignments)
        {
            yield return assignment.AssignedTo;
            yield return assignment.CreatedBy;
        }
        foreach (var assignment in redblock.RoleAssignments) yield return assignment.CreatedBy;
    }

    /// <summary>
    /// Looks up the username of each user. Users that can't be looked up are left out.
    /// </summary>
    private async Task<Dictionary<long, string>> GetUsernames(IEnumerable<long> userIds)
    {
        var lookups = await Task.WhenAll(userIds.Distinct().Select(async userId =>
        {
            if (UsernameCache.TryGetValue(userId, out string? cached) && cached is not null)
                return (UserId: userId, Username: cached);

            var result = await apiService.GetUserById(userId);
            if (!result.TryGetDataNonNull(out var user))
                return (UserId: userId, Username: (string?)null);

            UsernameCache.Set(userId, user.Username, UsernameLifetime);
            return (UserId: userId, Username: user.Username);
        }));

        return lookups.Where(l => l.Username is not null).ToDictionary(l => l.UserId, l => l.Username!);
    }
}
