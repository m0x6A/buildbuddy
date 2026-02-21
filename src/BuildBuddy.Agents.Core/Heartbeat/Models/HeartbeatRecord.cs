namespace BuildBuddy.Agents.Core.Heartbeat.Models;

public enum AgentStatus
{
    Active,
    Degraded,
    Error,
    Inactive
}

public sealed class HeartbeatRecord
{
    public required string AgentId { get; init; }
    public required DateTimeOffset Timestamp { get; init; }
    public required AgentStatus Status { get; init; }
    public required int TaskQueueDepth { get; init; }
    public required long SequenceNumber { get; init; }
}

public sealed class HeartbeatStatusFile
{
    public List<HeartbeatRecord> Records { get; set; } = [];
    public DateTimeOffset LastUpdated { get; set; }
}
