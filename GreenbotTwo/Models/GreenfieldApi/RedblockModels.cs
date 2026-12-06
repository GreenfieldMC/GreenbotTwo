namespace GreenbotTwo.Models.GreenfieldApi;

public class RedblockProject
{
    public required long ProjectId { get; init; }
    public required string ProjectName { get; init; }
    public required string ProjectKey { get; init; }
    public required long LastUsedRedblockKeyNumber { get; init; }
}

/// <summary>
/// The values accepted in a redblock status list.
/// </summary>
public static class RedblockStatuses
{
    public const char Delimiter = ',';

    /// <summary>
    /// Not a status: selects deleted redblocks, whatever their status.
    /// </summary>
    public const string Deleted = "deleted";

    /// <summary>
    /// The statuses a redblock can have, in their API casing.
    /// </summary>
    public static readonly IReadOnlyList<string> Statuses = ["Incomplete", "Pending", "Approved"];

    /// <summary>
    /// Every accepted value in lowercase, as suggested to users.
    /// </summary>
    public static readonly IReadOnlyList<string> AcceptedValues = [..Statuses.Select(s => s.ToLowerInvariant()), Deleted];
}

#region Redblock

/// <summary>
/// A redblock with its full history (GET /redblocks/{PROJECT-KEY}).
/// </summary>
public class Redblock
{
    public required string Key { get; init; }
    public required long KeyNumber { get; init; }
    public required string Message { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
    public required int Z { get; init; }
    public required long CreatedBy { get; init; }
    public required DateTime CreatedOn { get; init; }
    public long? UpdatedBy { get; init; }
    public DateTime? UpdatedOn { get; init; }
    public long? DeletedBy { get; init; }
    public DateTime? DeletedOn { get; init; }

    public required RedblockProject Project { get; init; }
    public List<RedblockStatus> Statuses { get; init; } = [];
    public List<RedblockUserAssignment> UserAssignments { get; init; } = [];
    public List<RedblockRoleAssignment> RoleAssignments { get; init; } = [];

    /// <summary>
    /// UUIDs of the Minecraft entities linked to this redblock.
    /// </summary>
    public List<Guid> Entities { get; init; } = [];

    /// <summary>
    /// The most recent status, or null when it has none.
    /// </summary>
    public RedblockStatus? CurrentStatus => Statuses.MaxBy(s => s.CreatedOn);
}

public record RedblockStatus(long StatusId, long RedblockId, string Status, long CreatedBy, DateTime CreatedOn);

public record RedblockUserAssignment(long UserAssignmentId, long RedblockId, long AssignedTo, long CreatedBy, DateTime CreatedOn);

public record RedblockRoleAssignment(long RoleAssignmentId, long RedblockId, string RoleName, long CreatedBy, DateTime CreatedOn);

#endregion

#region Search

/// <summary>
/// A location in a world, used to order and limit redblock searches.
/// </summary>
public class RedblockLocation
{
    public required long X { get; set; }
    public required long Y { get; set; }
    public required long Z { get; set; }
}

/// <summary>
/// The body of a redblock search (POST /redblocks/search/{projectKey}).
/// </summary>
public class RedblockSearchRequest
{
    /// <summary>
    /// The location to search around. If provided, the results will be ordered by distance from this location. If not provided, results will be ordered by index.
    /// </summary>
    public RedblockLocation? Location { get; set; }

    /// <summary>
    /// The radius around the Location to search within. Location must be provided to search within a given radius.
    /// </summary>
    public long? Radius { get; set; }

    /// <summary>
    /// How to order the results. Supported options are:
    /// <br/>- null = by distance from Location if provided, otherwise by index
    /// <br/>- "status" = by current status: Incomplete, Pending, Approved, any other or no status, then deleted redblocks last.
    /// Redblocks with the same status are ordered by distance from Location if provided, otherwise by key number.
    /// </summary>
    public string? OrderBy { get; set; }

    /// <summary>
    /// Groups of filters. A redblock is returned if it matches at least one group (OR); within a group every filter that is set must match (AND).
    /// An empty list applies no filtering. A filter that should apply to every alternative (e.g. "not deleted") must be repeated in each group.
    /// At most <see cref="MaxFilterGroups"/> groups are allowed, and each group must set at least one filter.
    /// </summary>
    public List<FilterGroup> FilterGroups { get; set; } = [];

    /// <summary>
    /// The maximum number of filter groups allowed in one search.
    /// </summary>
    public const int MaxFilterGroups = 10;

    /// <summary>
    /// Number of results to return per page.
    /// </summary>
    public int ResultsPerPage { get; set; } = 50;

    /// <summary>
    /// The current page of results to return.
    /// </summary>
    public long CurrentPage { get; set; } = 1;
}

/// <summary>
/// A set of filters that must all match (AND). Filters that are null are not used.
/// </summary>
public class FilterGroup
{
    /// <summary>
    /// Only match redblocks that match the StatusFilter. If null, status is not used for filtering.
    /// </summary>
    public StatusFilter? StatusFilter { get; set; }

    /// <summary>
    /// Only match redblocks that match the DeletionFilter. If null, deletion status is not used for filtering.
    /// </summary>
    public DeletionFilter? DeletionFilter { get; set; }

    /// <summary>
    /// Only match redblocks that match the UserAssignmentFilter. If null, user assignments are not used for filtering.
    /// </summary>
    public UserAssignmentFilter? UserAssignmentFilter { get; set; }

    /// <summary>
    /// Only match redblocks that match the RoleAssignmentFilter. If null, role assignments are not used for filtering.
    /// </summary>
    public RoleAssignmentFilter? RoleAssignmentFilter { get; set; }

    /// <summary>
    /// Only match redblocks that match the MessageFilter. If null, message content is not used for filtering.
    /// </summary>
    public MessageFilter? MessageFilter { get; set; }
}

/// <summary>
/// Match types used by the search filters.
/// </summary>
public static class FilterMatchType
{
    public const string Or = "or";
    public const string Not = "not";
    public const string And = "and";
    public const string Exact = "exact";
}

/// <summary>
/// Filter a redblock by its status
/// </summary>
public class StatusFilter
{
    /// <summary>
    /// Statuses to filter by with this status filter.
    /// </summary>
    public required List<string> Statuses { get; set; } = [];

    /// <summary>
    /// How to match a redblock with a status. Supported options are "or" or "not"
    /// <br/>- "or" + [] = no filtering
    /// <br/>- "or" + [...] = the current status is one of the statuses
    /// <br/>- "not" + [] = the redblock has a status
    /// <br/>- "not" + [...] = the redblock has a status that is none of the statuses
    /// </summary>
    public required string MatchType { get; set; }

    /// <summary>The current status is one of the statuses.</summary>
    public static StatusFilter AnyOf(IEnumerable<string> statuses) => new() { Statuses = [..statuses], MatchType = FilterMatchType.Or };

    /// <summary>The current status is none of the statuses.</summary>
    public static StatusFilter NoneOf(IEnumerable<string> statuses) => new() { Statuses = [..statuses], MatchType = FilterMatchType.Not };
}

/// <summary>
/// Filter a redblock by its deletion status
/// </summary>
public class DeletionFilter
{
    /// <summary>
    /// Users to filter by with this deletion filter.
    /// </summary>
    public required List<long> Users { get; set; } = [];

    /// <summary>
    /// How to match a redblock with a deletion user. Supported options are "or", "not", "and"
    /// <br/>- "or" + [] = no filtering
    /// <br/>- "or" + [...] = deleted by one of the users
    /// <br/>- "not" + [] = deleted by anyone
    /// <br/>- "not" + [...] = deleted by anyone except the users
    /// <br/>- "and" + [] = not deleted
    /// <br/>- "and" + [...] = rejected, a redblock can only be deleted by one user
    /// </summary>
    public required string MatchType { get; set; }

    /// <summary>Only redblocks that are not deleted.</summary>
    public static DeletionFilter NotDeleted() => new() { Users = [], MatchType = FilterMatchType.And };

    /// <summary>Only redblocks that are deleted, by anyone.</summary>
    public static DeletionFilter DeletedOnly() => new() { Users = [], MatchType = FilterMatchType.Not };

    /// <summary>Only redblocks deleted by one of the users.</summary>
    public static DeletionFilter DeletedByAny(IEnumerable<long> userIds) => new() { Users = [..userIds], MatchType = FilterMatchType.Or };
}

/// <summary>
/// Filter a redblock by its user assignments
/// </summary>
public class UserAssignmentFilter
{
    /// <summary>
    /// Users to filter by with this user assignment filter.
    /// </summary>
    public required List<long> Users { get; set; } = [];

    /// <summary>
    /// How to match a redblock with a user assignment user. Supported options are "or", "not", "and", "exact"
    /// <br/>- "or" + [] = no filtering
    /// <br/>- "or" + [...] = assigned to at least one of the users
    /// <br/>- "not" + [] = has at least one user assigned
    /// <br/>- "not" + [...] = assigned to none of the users, including redblocks with no users assigned
    /// <br/>- "and" + [] = has no users assigned
    /// <br/>- "and" + [...] = assigned to every one of the users, other users may also be assigned
    /// <br/>- "exact" + [] = has no users assigned
    /// <br/>- "exact" + [...] = assigned to every one of the users and no other users
    /// </summary>
    public required string MatchType { get; set; }

    public static UserAssignmentFilter AssignedToAny(IEnumerable<long> userIds) => new() { Users = [..userIds], MatchType = FilterMatchType.Or };
    public static UserAssignmentFilter AssignedToAll(IEnumerable<long> userIds) => new() { Users = [..userIds], MatchType = FilterMatchType.And };
    public static UserAssignmentFilter AssignedToExactly(IEnumerable<long> userIds) => new() { Users = [..userIds], MatchType = FilterMatchType.Exact };
    public static UserAssignmentFilter NotAssignedTo(IEnumerable<long> userIds) => new() { Users = [..userIds], MatchType = FilterMatchType.Not };
    public static UserAssignmentFilter Unassigned() => new() { Users = [], MatchType = FilterMatchType.And };
    public static UserAssignmentFilter Assigned() => new() { Users = [], MatchType = FilterMatchType.Not };
}

/// <summary>
/// Filter a redblock by its role assignments
/// </summary>
public class RoleAssignmentFilter
{
    /// <summary>
    /// Roles to filter by with this role assignment filter.
    /// </summary>
    public required List<string> Roles { get; set; } = [];

    /// <summary>
    /// How to match a redblock with a role assignment role. Supported options are "or", "not", "and", "exact"
    /// <br/>- "or" + [] = no filtering
    /// <br/>- "or" + [...] = assigned at least one of the roles
    /// <br/>- "not" + [] = has at least one role assigned
    /// <br/>- "not" + [...] = assigned none of the roles, including redblocks with no roles assigned
    /// <br/>- "and" + [] = has no roles assigned
    /// <br/>- "and" + [...] = assigned every one of the roles, other roles may also be assigned
    /// <br/>- "exact" + [] = has no roles assigned
    /// <br/>- "exact" + [...] = assigned every one of the roles and no other roles
    /// </summary>
    public required string MatchType { get; set; }

    public static RoleAssignmentFilter AssignedToAny(IEnumerable<string> roles) => new() { Roles = [..roles], MatchType = FilterMatchType.Or };
    public static RoleAssignmentFilter AssignedToAll(IEnumerable<string> roles) => new() { Roles = [..roles], MatchType = FilterMatchType.And };
    public static RoleAssignmentFilter AssignedToExactly(IEnumerable<string> roles) => new() { Roles = [..roles], MatchType = FilterMatchType.Exact };
    public static RoleAssignmentFilter NotAssignedTo(IEnumerable<string> roles) => new() { Roles = [..roles], MatchType = FilterMatchType.Not };
    public static RoleAssignmentFilter Unassigned() => new() { Roles = [], MatchType = FilterMatchType.And };
}

/// <summary>
/// Filter a redblock by its message content
/// </summary>
public class MessageFilter
{
    /// <summary>
    /// Message content to filter by with this message filter.
    /// </summary>
    public required string Content { get; set; }

    /// <summary>
    /// How to match a redblock with the message content. Supported options are:
    /// <br/>- "contains"
    /// <br/>- "exact"
    /// <br/>- "startsWith"
    /// <br/>- "endsWith"
    /// </summary>
    public required string MatchType { get; set; }

    public static MessageFilter Contains(string content) => new() { Content = content, MatchType = "contains" };
    public static MessageFilter Exactly(string content) => new() { Content = content, MatchType = "exact" };
    public static MessageFilter StartsWith(string content) => new() { Content = content, MatchType = "startsWith" };
    public static MessageFilter EndsWith(string content) => new() { Content = content, MatchType = "endsWith" };
}

/// <summary>
/// The result of a redblock search.
/// </summary>
public class RedblockSearchResult
{
    /// <summary>
    /// The redblocks on the requested page.
    /// </summary>
    public required List<SearchedRedblockResult> Results { get; init; } = [];

    /// <summary>
    /// Total number of results matching the search criteria across all pages.
    /// </summary>
    public required long TotalResults { get; init; }
}

/// <summary>
/// A lightweight redblock returned from a search.
/// </summary>
public class SearchedRedblockResult
{
    public required string Key { get; init; }
    public required string Message { get; init; }
    public required string Status { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
    public required int Z { get; init; }
    public required long CreatedBy { get; init; }
    public required DateTime CreatedOn { get; init; }
    public long? UpdatedBy { get; init; }
    public DateTime? UpdatedOn { get; init; }
    public long? DeletedBy { get; init; }
    public DateTime? DeletedOn { get; init; }
    public double? Distance { get; init; }
}

#endregion

#region Listing

/// <summary>
/// A redblock search in one project, to show in chat.
/// </summary>
public class RedblockListQuery
{
    /// <summary>
    /// The project to search.
    /// </summary>
    public required string ProjectKey { get; init; }

    /// <summary>
    /// The filter groups sent with each search. See <see cref="RedblockSearchRequest.FilterGroups"/>.
    /// </summary>
    public required List<FilterGroup> FilterGroups { get; init; }

    /// <summary>
    /// What is shown to the user about the query, as label/value pairs (e.g. "Status" / "incomplete, pending").
    /// </summary>
    public required List<KeyValuePair<string, string>> Description { get; init; }

    /// <summary>
    /// Redblocks per page, 1 to <see cref="MaxPageSize"/>. Each redblock uses 3 of a message's 40 components, so a smaller
    /// page leaves room for other components in the same message (e.g. 9 per page frees 3).
    /// </summary>
    public int PageSize { get; init; } = MaxPageSize;

    /// <summary>
    /// The most redblocks a page can hold: a page of 10 uses all 40 components of a message.
    /// </summary>
    public const int MaxPageSize = 10;
}

#endregion
