using GreenbotTwo.Models.GreenfieldApi;

namespace GreenbotTwo.Services.Outbox;

/// <summary>
/// Handles one type of message from the api's outbox. Register implementations with
/// <c>services.AddTransient&lt;IOutboxMessageHandler, X&gt;()</c>; <see cref="OutboxPollingService"/> then takes and dispatches
/// messages of that type. The bot's api client needs the role "Outbox.{category}.Read" (or "Outbox.{category}") for the type.
/// </summary>
public interface IOutboxMessageHandler
{
    /// <summary>
    /// The message type this handles, as {category}.{name}, e.g. "redblock.changed".
    /// </summary>
    string Type { get; }

    /// <summary>
    /// Handles a message. The message has already been removed from the outbox, so it is not retried if this throws.
    /// </summary>
    Task Handle(OutboxMessage message, CancellationToken cancellationToken);
}
