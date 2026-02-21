using BuildBuddy.Agents.Core.Heartbeat.Models;
using Orleans;

namespace BuildBuddy.Agents.Core.Grains;

[GenerateSerializer]
public sealed class HeartbeatGrainState
{
    [Id(0)] public HeartbeatRecord? Latest { get; set; }
    [Id(1)] public long SequenceNumber { get; set; }
    [Id(2)] public int MissCount { get; set; }
    [Id(3)] public bool AlertSent { get; set; }
    [Id(4)] public string AgentId { get; set; } = string.Empty;
    [Id(5)] public string AgentDisplayName { get; set; } = string.Empty;
    [Id(6)] public TimeSpan HeartbeatInterval { get; set; } = TimeSpan.FromSeconds(60);
    [Id(7)] public int MissedHeartbeatThreshold { get; set; } = 3;
}
