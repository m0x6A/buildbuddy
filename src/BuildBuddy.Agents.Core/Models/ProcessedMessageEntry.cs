namespace BuildBuddy.Agents.Core.Models;

public enum MessageDisposition
{
    Responded,
    Flagged,
    Categorized,
    Claimed,
    Skipped
}

public sealed class ProcessedMessageEntry
{
    public required string MessageId { get; init; }
    public required string AgentId { get; init; }
    public required DateTimeOffset ProcessedAt { get; init; }
    public required MessageDisposition Disposition { get; init; }
}

public sealed class ProcessedMessageFile
{
    public string AgentId { get; set; } = string.Empty;
    public List<ProcessedMessageEntry> Entries { get; set; } = [];
    public DateTimeOffset LastUpdated { get; set; }
}
