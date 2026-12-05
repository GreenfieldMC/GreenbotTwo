using System.Text.Json;

namespace GreenbotTwo.Models.GreenfieldApi;

/// <summary>
/// A message taken from the api's outbox.
/// </summary>
public class OutboxMessage
{
    /// <summary>
    /// Increases with every message published, so messages can be ordered and told apart in logs.
    /// </summary>
    public required long Id { get; init; }

    /// <summary>
    /// The message type, as {category}.{name}, e.g. "redblock.changed". Taking or publishing a type needs the api role
    /// "Outbox.{category}" (or "Outbox" for every category), or only one of them with "Outbox.{category}.Write" / ".Read".
    /// </summary>
    public required string Type { get; init; }

    /// <summary>
    /// The message content. Its shape depends on the type.
    /// </summary>
    public required JsonElement Data { get; init; }

    /// <summary>
    /// When the message was published (UTC).
    /// </summary>
    public required DateTime CreatedOn { get; init; }
}

public class OutboxPublishRequest
{
    public required string Type { get; init; }
    public required object Data { get; init; }
}

public class OutboxTakeRequest
{
    /// <summary>
    /// The message types to take. If empty, takes from every category the client may use.
    /// </summary>
    public List<string> Types { get; init; } = [];

    /// <summary>
    /// The most messages to return, 1 to 500.
    /// </summary>
    public int Limit { get; init; } = 100;
}
