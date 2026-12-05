namespace GreenbotTwo.Configuration.Models;

public class OutboxSettings
{
    /// <summary>
    /// How often the bot checks the api's outbox for new messages, in seconds.
    /// </summary>
    public int PollIntervalSeconds { get; init; } = 5;
}
