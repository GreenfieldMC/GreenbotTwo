using System.Net;
using GreenbotTwo.Embeds;
using GreenbotTwo.Extensions;
using GreenbotTwo.Models.Forms;
using GreenbotTwo.Models.GreenfieldApi;
using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using NetCord;
using NetCord.Rest;

namespace GreenbotTwo.Services;

public class RedblockSearchService(IGreenfieldApiService apiService, ILogger<RedblockSearchService> logger) : IRedblockSearchService
{
    private const string Title = "### Redblock Search";
    private static readonly TimeSpan FormLifetime = TimeSpan.FromMinutes(30);
    private static readonly MemoryCache FormCache = new(new MemoryCacheOptions());

    // parts of a search, used in custom IDs
    private const string StatusPart = "status";
    private const string DeletedPart = "deleted";
    private const string UsersPart = "users";
    private const string RolesPart = "roles";
    private const string MessagePart = "message";

    // custom IDs of the inputs inside the edit modals
    private const string MatchInputId = "match";
    private const string StatusesInputId = "statuses";
    private const string UsersInputId = "users";
    private const string RolesInputId = "roles";
    private const string MessageInputId = "message";

    private const int MaxUsers = 25;
    private const int MaxRolesLength = 400;
    private const int MaxMessageLength = 200;

    private static readonly Result ExpiredResult = Result.Failure("This search has expired. Please run `/redblock search` again.", HttpStatusCode.NotFound);

    /// <inheritdoc />
    public ComponentContainerProperties Start(RedblockProject project)
    {
        var formId = Guid.NewGuid().ToString("N");
        FormCache.Set(formId, new RedblockSearchForm(project.ProjectKey, project.ProjectName), new MemoryCacheEntryOptions { SlidingExpiration = FormLifetime });
        return RenderBuilder(formId);
    }

    /// <inheritdoc />
    public ComponentContainerProperties RenderBuilder(string formId)
    {
        if (!TryGetForm(formId, out var form))
            return new ComponentContainerProperties([new TextDisplayProperties($"{Title}\n{ExpiredResult.ErrorMessage}")]).WithAccentColor(ColorHelpers.Failure);

        return new ComponentContainerProperties([
            new TextDisplayProperties($"{Title}\n**Project:** {form.ProjectName} ({form.ProjectKey})"),
            new ComponentSeparatorProperties(),
            PartSection(formId, StatusPart, "Status", form.DescribeStatus()),
            PartSection(formId, DeletedPart, "Deleted", form.DescribeDeletion(), UnlinkedWarning(form.DeletionMatch.NeedsValues() ? form.DeletionUsers : null)),
            PartSection(formId, UsersPart, "Users", form.DescribeUsers(), UnlinkedWarning(form.UserMatch.NeedsValues() ? form.AssignedUsers : null)),
            PartSection(formId, RolesPart, "Roles", form.DescribeRoles()),
            PartSection(formId, MessagePart, "Message", form.DescribeMessage()),
            new ComponentSeparatorProperties(),
            new ActionRowProperties([
                new ButtonProperties($"{IRedblockSearchService.RunButtonId}:{formId}", "Search", ButtonStyle.Primary),
                new ButtonProperties($"{IRedblockSearchService.ResetButtonId}:{formId}", "Reset", ButtonStyle.Secondary)
            ])
        ]).WithAccentColor(ColorHelpers.Info);
    }

    private static ComponentSectionProperties PartSection(string formId, string part, string label, string description, string? warning = null)
    {
        var text = $"**{label}:** {description}";
        if (warning is not null) text += $"\n-# {warning}";

        return new ComponentSectionProperties(new ButtonProperties($"{IRedblockSearchService.EditButtonId}:{formId}:{part}", "Edit", ButtonStyle.Secondary))
            .WithComponents([new TextDisplayProperties(text)]);
    }

    private static string? UnlinkedWarning(RedblockSearchUsers? users)
    {
        if (users is null || users.UnlinkedDiscordIds.Count == 0) return null;
        return $"Left out, no linked Minecraft account: {string.Join(", ", users.UnlinkedDiscordIds.Select(id => id.Mention()))}";
    }

    #region Edit modals

    /// <inheritdoc />
    public ModalProperties? GetEditModal(string formId, string part)
    {
        if (!TryGetForm(formId, out var form)) return null;

        IEnumerable<IModalComponentProperties>? components = part switch
        {
            StatusPart =>
            [
                MatchRadio("Match", form.StatusMatch,
                    (StatusMatch.AnyOf, "Is one of", "The current status is one of the checked statuses"),
                    (StatusMatch.NoneOf, "Is none of", "The current status is none of the checked statuses")),
                new LabelProperties("Statuses", new CheckboxGroupProperties(StatusesInputId,
                        RedblockStatuses.Statuses.Select(s => new CheckboxGroupOptionProperties(s, s).WithDefault(form.Statuses.Contains(s))))
                    .WithRequired(false)
                    .WithMinValues(0)
                    .WithMaxValues(RedblockStatuses.Statuses.Count))
                    .WithDescription("Check none to not filter by status.")
            ],
            DeletedPart =>
            [
                MatchRadio("Match", form.DeletionMatch,
                    (DeletionMatch.NotDeleted, "Not deleted", null),
                    (DeletionMatch.DeletedByAnyone, "Deleted by anyone", null),
                    (DeletionMatch.DeletedByAnyOf, "Deleted by any of these users", null),
                    (DeletionMatch.DeletedByAnyoneExcept, "Deleted by anyone except these users", null),
                    (DeletionMatch.NoFilter, "No filter", "Deleted or not")),
                UserPicker("Users", form.DeletionUsers, "Only used by the \"these users\" options.")
            ],
            UsersPart =>
            [
                MatchRadio("Match", form.UserMatch,
                    (AssignmentMatch.AnyOf, "Assigned to any of these users", null),
                    (AssignmentMatch.AllOf, "Assigned to all of these users", "Other users may also be assigned"),
                    (AssignmentMatch.Exactly, "Assigned to exactly these users", "And no one else"),
                    (AssignmentMatch.NoneOf, "Not assigned to these users", "Includes redblocks with no one assigned"),
                    (AssignmentMatch.Unassigned, "Not assigned to anyone", null),
                    (AssignmentMatch.AssignedToAnyone, "Assigned to anyone", null),
                    (AssignmentMatch.NoFilter, "No filter", null)),
                UserPicker("Users", form.AssignedUsers, "Only used by the \"these users\" options.")
            ],
            RolesPart =>
            [
                MatchRadio("Match", form.RoleMatch,
                    (AssignmentMatch.AnyOf, "Assigned any of these roles", null),
                    (AssignmentMatch.AllOf, "Assigned all of these roles", "Other roles may also be assigned"),
                    (AssignmentMatch.Exactly, "Assigned exactly these roles", "And no other roles"),
                    (AssignmentMatch.NoneOf, "Not assigned these roles", "Includes redblocks with no roles assigned"),
                    (AssignmentMatch.Unassigned, "No roles assigned", null),
                    (AssignmentMatch.AssignedToAnyone, "Any role assigned", null),
                    (AssignmentMatch.NoFilter, "No filter", null)),
                new LabelProperties("Roles", TextInput(RolesInputId, string.Join(", ", form.Roles), MaxRolesLength, "builder, architect"))
                    .WithDescription("Separate roles with commas. Only used by the \"these roles\" options.")
            ],
            MessagePart =>
            [
                MatchRadio("Match", form.MessageMatch,
                    (MessageMatch.Contains, "Contains", null),
                    (MessageMatch.Exact, "Is exactly", null),
                    (MessageMatch.StartsWith, "Starts with", null),
                    (MessageMatch.EndsWith, "Ends with", null),
                    (MessageMatch.Fuzzy, "Fuzzy", "Close matches, allowing small differences")),
                new LabelProperties("Message", TextInput(MessageInputId, form.MessageContent, MaxMessageLength, "Text to look for"))
                    .WithDescription("Leave empty to not filter by message.")
            ],
            _ => null
        };

        if (components is null) return null;

        var title = part switch
        {
            StatusPart => "Filter by status",
            DeletedPart => "Filter by deletion",
            UsersPart => "Filter by assigned users",
            RolesPart => "Filter by assigned roles",
            _ => "Filter by message"
        };

        return new ModalProperties($"{IRedblockSearchService.EditModalId}:{formId}:{part}", title).WithComponents(components);
    }

    private static LabelProperties MatchRadio<TMatch>(string label, TMatch current, params (TMatch Value, string Label, string? Description)[] options) where TMatch : struct, Enum
    {
        var radio = new RadioGroupProperties(MatchInputId, options.Select(o =>
        {
            var option = new RadioGroupOptionProperties(o.Label, o.Value.ToString()).WithDefault(o.Value.Equals(current));
            return o.Description is null ? option : option.WithDescription(o.Description);
        })).WithRequired();

        return new LabelProperties(label, radio);
    }

    private static LabelProperties UserPicker(string label, RedblockSearchUsers current, string description)
    {
        var picker = new UserMenuProperties(UsersInputId)
            .WithRequired(false)
            .WithMinValues(0)
            .WithMaxValues(MaxUsers)
            .WithPlaceholder("Pick users");
        if (current.DiscordIds.Count > 0)
            picker.WithDefaultValues(current.DiscordIds);

        return new LabelProperties(label, picker).WithDescription(description);
    }

    private static TextInputProperties TextInput(string customId, string current, int maxLength, string placeholder)
    {
        var input = new TextInputProperties(customId, TextInputStyle.Short)
            .WithRequired(false)
            .WithMaxLength(maxLength)
            .WithPlaceholder(placeholder);
        if (!string.IsNullOrEmpty(current))
            input.WithValue(current);
        return input;
    }

    #endregion

    #region Applying edits

    /// <inheritdoc />
    public async Task<Result> ApplyEdit(string formId, string part, IReadOnlyList<IModalComponent> components)
    {
        if (!TryGetForm(formId, out var form)) return ExpiredResult;

        var matchValue = components.FromLabel<RadioGroup>(MatchInputId)?.SelectedValue;

        switch (part)
        {
            case StatusPart:
            {
                if (!Enum.TryParse<StatusMatch>(matchValue, out var match)) return InvalidMatch();
                var checkedValues = components.FromLabel<CheckboxGroup>(StatusesInputId)?.CheckedValues ?? [];
                form.StatusMatch = match;
                form.Statuses = RedblockStatuses.Statuses.Where(checkedValues.Contains).ToList();
                return Result.Success();
            }
            case DeletedPart:
            {
                if (!Enum.TryParse<DeletionMatch>(matchValue, out var match)) return InvalidMatch();
                var usersResult = await ResolveUsers(components);
                if (!usersResult.TryGetDataNonNull(out var users)) return usersResult;
                if (match.NeedsValues() && !users.UserIds.Any())
                    return Result.Failure("Pick at least one user with a linked Minecraft account for that option.");

                form.DeletionMatch = match;
                form.DeletionUsers = users;
                return Result.Success();
            }
            case UsersPart:
            {
                if (!Enum.TryParse<AssignmentMatch>(matchValue, out var match)) return InvalidMatch();
                var usersResult = await ResolveUsers(components);
                if (!usersResult.TryGetDataNonNull(out var users)) return usersResult;
                if (match.NeedsValues() && !users.UserIds.Any())
                    return Result.Failure("Pick at least one user with a linked Minecraft account for that option.");

                form.UserMatch = match;
                form.AssignedUsers = users;
                return Result.Success();
            }
            case RolesPart:
            {
                if (!Enum.TryParse<AssignmentMatch>(matchValue, out var match)) return InvalidMatch();
                var roles = (components.FromLabel<TextInput>(RolesInputId)?.Value ?? "")
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (match.NeedsValues() && roles.Count == 0)
                    return Result.Failure("Enter at least one role for that option.");

                form.RoleMatch = match;
                form.Roles = roles;
                return Result.Success();
            }
            case MessagePart:
            {
                if (!Enum.TryParse<MessageMatch>(matchValue, out var match)) return InvalidMatch();
                form.MessageMatch = match;
                form.MessageContent = (components.FromLabel<TextInput>(MessageInputId)?.Value ?? "").Trim();
                return Result.Success();
            }
            default:
                return Result.Failure("Unknown part of the search.");
        }
    }

    private static Result InvalidMatch() => Result.Failure("Pick one of the match options.");

    /// <summary>
    /// Resolves the users picked in a modal to their linked Greenfield accounts.
    /// </summary>
    private async Task<Result<RedblockSearchUsers>> ResolveUsers(IReadOnlyList<IModalComponent> components)
    {
        var picker = components.FromLabel<UserMenu>(UsersInputId);
        var discordUsers = picker?.SelectedValues ?? [];

        var lookups = await Task.WhenAll(discordUsers.Select(async u => (DiscordUser: u, Result: await apiService.GetUsersConnectedToDiscordAccount(u.Id))));

        var users = new RedblockSearchUsers();
        foreach (var (discordUser, result) in lookups)
        {
            users.DiscordIds.Add(discordUser.Id);
            if (result.TryGetData(out var connection) && connection is { Users.Count: > 0 })
            {
                users.GreenfieldUsers.AddRange(connection.Users);
                continue;
            }

            if (result.StatusCode != HttpStatusCode.NotFound && !result.IsSuccessful)
            {
                logger.LogWarning("Failed to look up linked accounts of {DiscordUser} ({DiscordId}). Status code: {StatusCode}, Error: {Error}", discordUser.Username, discordUser.Id, result.StatusCode, result.ErrorMessage);
                return Result<RedblockSearchUsers>.Failure($"Could not look up the linked accounts of {discordUser.Id.Mention()}. Please try again later.", result.StatusCode);
            }

            users.UnlinkedDiscordIds.Add(discordUser.Id);
        }

        return Result<RedblockSearchUsers>.Success(users);
    }

    #endregion

    /// <inheritdoc />
    public bool Reset(string formId)
    {
        if (!TryGetForm(formId, out var form)) return false;
        form.Reset();
        return true;
    }

    /// <inheritdoc />
    public RedblockListQuery? ToListQuery(string formId)
    {
        if (!TryGetForm(formId, out var form)) return null;

        var filterGroup = form.ToFilterGroup();

        // only the parts that filter something are worth listing above the results
        var description = new List<KeyValuePair<string, string>> { new("Project", $"{form.ProjectName} ({form.ProjectKey})") };
        void AddIfFiltered(string label, string value)
        {
            if (value != "no filter") description.Add(new KeyValuePair<string, string>(label, value));
        }
        AddIfFiltered("Status", form.DescribeStatus());
        AddIfFiltered("Deleted", form.DescribeDeletion());
        AddIfFiltered("Users", form.DescribeUsers());
        AddIfFiltered("Roles", form.DescribeRoles());
        AddIfFiltered("Message", form.DescribeMessage());

        return new RedblockListQuery
        {
            ProjectKey = form.ProjectKey,
            FilterGroups = filterGroup is null ? [] : [filterGroup],
            Description = description
        };
    }

    private static bool TryGetForm(string formId, out RedblockSearchForm form)
    {
        if (FormCache.TryGetValue(formId, out RedblockSearchForm? found) && found is not null)
        {
            form = found;
            return true;
        }

        form = null!;
        return false;
    }
}
