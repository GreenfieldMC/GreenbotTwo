using GreenbotTwo.Models.GreenfieldApi;

namespace GreenbotTwo.Models.Forms;

/// <summary>
/// The query being built with /redblock search. Each part maps onto one filter of a <see cref="FilterGroup"/>.
/// </summary>
public class RedblockSearchForm(string projectKey, string projectName)
{
    public static readonly IReadOnlyList<string> DefaultStatuses = ["Incomplete", "Pending"];

    public string ProjectKey { get; } = projectKey;
    public string ProjectName { get; } = projectName;

    public StatusMatch StatusMatch { get; set; }
    public List<string> Statuses { get; set; } = [..DefaultStatuses];

    public DeletionMatch DeletionMatch { get; set; } = DeletionMatch.NotDeleted;
    public RedblockSearchUsers DeletionUsers { get; set; } = new();

    public AssignmentMatch UserMatch { get; set; }
    public RedblockSearchUsers AssignedUsers { get; set; } = new();

    public AssignmentMatch RoleMatch { get; set; }
    public List<string> Roles { get; set; } = [];

    public MessageMatch MessageMatch { get; set; }
    public string MessageContent { get; set; } = "";

    /// <summary>
    /// Defaults match /redblock list: incomplete or pending, not deleted, nothing else filtered.
    /// </summary>
    public void Reset()
    {
        StatusMatch = StatusMatch.AnyOf;
        Statuses = [..DefaultStatuses];
        DeletionMatch = DeletionMatch.NotDeleted;
        DeletionUsers = new RedblockSearchUsers();
        UserMatch = AssignmentMatch.NoFilter;
        AssignedUsers = new RedblockSearchUsers();
        RoleMatch = AssignmentMatch.NoFilter;
        Roles = [];
        MessageMatch = MessageMatch.Contains;
        MessageContent = "";
    }

    /// <summary>
    /// Builds the filter group for this form, or null when nothing is filtered (the API rejects an empty group).
    /// </summary>
    public FilterGroup? ToFilterGroup()
    {
        var group = new FilterGroup
        {
            StatusFilter = Statuses.Count == 0
                ? null
                : StatusMatch == StatusMatch.AnyOf ? StatusFilter.AnyOf(Statuses) : StatusFilter.NoneOf(Statuses),
            DeletionFilter = DeletionMatch switch
            {
                DeletionMatch.NotDeleted => DeletionFilter.NotDeleted(),
                DeletionMatch.DeletedByAnyone => DeletionFilter.DeletedOnly(),
                DeletionMatch.DeletedByAnyOf => DeletionFilter.DeletedByAny(DeletionUsers.UserIds),
                DeletionMatch.DeletedByAnyoneExcept => new DeletionFilter { Users = [..DeletionUsers.UserIds], MatchType = FilterMatchType.Not },
                _ => null
            },
            UserAssignmentFilter = UserMatch switch
            {
                AssignmentMatch.AnyOf => UserAssignmentFilter.AssignedToAny(AssignedUsers.UserIds),
                AssignmentMatch.AllOf => UserAssignmentFilter.AssignedToAll(AssignedUsers.UserIds),
                AssignmentMatch.Exactly => UserAssignmentFilter.AssignedToExactly(AssignedUsers.UserIds),
                AssignmentMatch.NoneOf => UserAssignmentFilter.NotAssignedTo(AssignedUsers.UserIds),
                AssignmentMatch.Unassigned => UserAssignmentFilter.Unassigned(),
                AssignmentMatch.AssignedToAnyone => UserAssignmentFilter.Assigned(),
                _ => null
            },
            RoleAssignmentFilter = RoleMatch switch
            {
                AssignmentMatch.AnyOf => RoleAssignmentFilter.AssignedToAny(Roles),
                AssignmentMatch.AllOf => RoleAssignmentFilter.AssignedToAll(Roles),
                AssignmentMatch.Exactly => RoleAssignmentFilter.AssignedToExactly(Roles),
                AssignmentMatch.NoneOf => RoleAssignmentFilter.NotAssignedTo(Roles),
                AssignmentMatch.Unassigned => RoleAssignmentFilter.Unassigned(),
                AssignmentMatch.AssignedToAnyone => new RoleAssignmentFilter { Roles = [], MatchType = FilterMatchType.Not },
                _ => null
            },
            MessageFilter = string.IsNullOrWhiteSpace(MessageContent)
                ? null
                : new MessageFilter { Content = MessageContent, MatchType = MessageMatch.ToApiValue() }
        };

        return group is { StatusFilter: null, DeletionFilter: null, UserAssignmentFilter: null, RoleAssignmentFilter: null, MessageFilter: null }
            ? null
            : group;
    }

    #region Descriptions

    public string DescribeStatus()
    {
        if (Statuses.Count == 0) return "no filter";
        var list = string.Join(", ", Statuses.Select(s => s.ToLowerInvariant()));
        return StatusMatch == StatusMatch.AnyOf ? $"is one of {list}" : $"is none of {list}";
    }

    public string DescribeDeletion() => DeletionMatch switch
    {
        DeletionMatch.NotDeleted => "not deleted",
        DeletionMatch.DeletedByAnyone => "deleted by anyone",
        DeletionMatch.DeletedByAnyOf => $"deleted by any of {DeletionUsers.Describe()}",
        DeletionMatch.DeletedByAnyoneExcept => $"deleted by anyone except {DeletionUsers.Describe()}",
        _ => "no filter"
    };

    public string DescribeUsers() => UserMatch switch
    {
        AssignmentMatch.AnyOf => $"assigned to any of {AssignedUsers.Describe()}",
        AssignmentMatch.AllOf => $"assigned to all of {AssignedUsers.Describe()}",
        AssignmentMatch.Exactly => $"assigned to exactly {AssignedUsers.Describe()}",
        AssignmentMatch.NoneOf => $"not assigned to {AssignedUsers.Describe()}",
        AssignmentMatch.Unassigned => "not assigned to anyone",
        AssignmentMatch.AssignedToAnyone => "assigned to anyone",
        _ => "no filter"
    };

    public string DescribeRoles()
    {
        var list = string.Join(", ", Roles);
        return RoleMatch switch
        {
            AssignmentMatch.AnyOf => $"assigned any of {list}",
            AssignmentMatch.AllOf => $"assigned all of {list}",
            AssignmentMatch.Exactly => $"assigned exactly {list}",
            AssignmentMatch.NoneOf => $"not assigned {list}",
            AssignmentMatch.Unassigned => "no roles assigned",
            AssignmentMatch.AssignedToAnyone => "any role assigned",
            _ => "no filter"
        };
    }

    public string DescribeMessage()
    {
        if (string.IsNullOrWhiteSpace(MessageContent)) return "no filter";
        var verb = MessageMatch switch
        {
            MessageMatch.Exact => "is exactly",
            MessageMatch.StartsWith => "starts with",
            MessageMatch.EndsWith => "ends with",
            MessageMatch.Fuzzy => "is like",
            _ => "contains"
        };
        return $"{verb} \"{MessageContent}\"";
    }

    #endregion
}

/// <summary>
/// Discord users picked in the search builder, and the Greenfield accounts they resolve to.
/// </summary>
public class RedblockSearchUsers
{
    /// <summary>
    /// Every Discord user that was picked, linked or not.
    /// </summary>
    public List<ulong> DiscordIds { get; init; } = [];

    /// <summary>
    /// Every Greenfield account linked to the picked Discord users.
    /// </summary>
    public List<User> GreenfieldUsers { get; init; } = [];

    /// <summary>
    /// Picked Discord users with no linked Greenfield account. They are left out of the search.
    /// </summary>
    public List<ulong> UnlinkedDiscordIds { get; init; } = [];

    public IEnumerable<long> UserIds => GreenfieldUsers.Select(u => u.UserId).Distinct();

    public string Describe() => GreenfieldUsers.Count == 0
        ? "nobody"
        : string.Join(", ", GreenfieldUsers.Select(u => u.Username).Distinct());
}

public enum StatusMatch
{
    AnyOf,
    NoneOf
}

public enum DeletionMatch
{
    NoFilter,
    NotDeleted,
    DeletedByAnyone,
    DeletedByAnyOf,
    DeletedByAnyoneExcept
}

/// <summary>
/// How users or roles assigned to a redblock are matched.
/// </summary>
public enum AssignmentMatch
{
    NoFilter,
    AnyOf,
    AllOf,
    Exactly,
    NoneOf,
    Unassigned,
    AssignedToAnyone
}

public enum MessageMatch
{
    Contains,
    Exact,
    StartsWith,
    EndsWith,
    Fuzzy
}

public static class RedblockSearchMatchExtensions
{
    public static string ToApiValue(this MessageMatch match) => match switch
    {
        MessageMatch.Exact => "exact",
        MessageMatch.StartsWith => "startsWith",
        MessageMatch.EndsWith => "endsWith",
        MessageMatch.Fuzzy => "fuzzy",
        _ => "contains"
    };

    /// <summary>
    /// Whether the match only makes sense with at least one user or role picked.
    /// </summary>
    public static bool NeedsValues(this AssignmentMatch match) =>
        match is AssignmentMatch.AnyOf or AssignmentMatch.AllOf or AssignmentMatch.Exactly or AssignmentMatch.NoneOf;

    /// <summary>
    /// Whether the match only makes sense with at least one user picked.
    /// </summary>
    public static bool NeedsValues(this DeletionMatch match) =>
        match is DeletionMatch.DeletedByAnyOf or DeletionMatch.DeletedByAnyoneExcept;
}
