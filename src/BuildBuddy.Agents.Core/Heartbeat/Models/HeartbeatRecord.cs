using Orleans;

namespace BuildBuddy.Agents.Core.Heartbeat.Models;

[GenerateSerializer]
public enum AgentStatus
{
    Active,
    Degraded,
    Error,
    Inactive
}

[GenerateSerializer]
public sealed class HeartbeatRecord
{
    [Id(0)] public required string AgentId { get; init; }
    [Id(1)] public required DateTimeOffset Timestamp { get; init; }
    [Id(2)] public required AgentStatus Status { get; init; }
    [Id(3)] public required int TaskQueueDepth { get; init; }
    [Id(4)] public required long SequenceNumber { get; init; }
}

public sealed class HeartbeatStatusFile
{
    public List<HeartbeatRecord> Records { get; set; } = [];
    public DateTimeOffset LastUpdated { get; set; }
}
