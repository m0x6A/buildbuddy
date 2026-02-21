using Orleans;

namespace BuildBuddy.Agents.Core.Models;

[GenerateSerializer]
public enum MessageDisposition
{
    Responded,
    Flagged,
    Categorized,
    Claimed,
    Skipped
}

[GenerateSerializer]
public sealed class ProcessedMessageEntry
{
    [Id(0)] public required string MessageId { get; init; }
    [Id(1)] public required string AgentId { get; init; }
    [Id(2)] public required DateTimeOffset ProcessedAt { get; init; }
    [Id(3)] public required MessageDisposition Disposition { get; init; }
}

public sealed class ProcessedMessageFile
{
    public string AgentId { get; set; } = string.Empty;
    public List<ProcessedMessageEntry> Entries { get; set; } = [];
    public DateTimeOffset LastUpdated { get; set; }
}
