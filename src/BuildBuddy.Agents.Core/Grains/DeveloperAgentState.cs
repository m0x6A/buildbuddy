using BuildBuddy.Agents.Core.Heartbeat.Models;
using BuildBuddy.Agents.Core.Models;
using Orleans;

namespace BuildBuddy.Agents.Core.Grains;

[GenerateSerializer]
public sealed class DeveloperAgentState
{
    [Id(0)] public Dictionary<string, ProcessedMessageEntry> ProcessedMessages { get; set; } = new();
    [Id(1)] public long SequenceNumber { get; set; }
    [Id(2)] public AgentStatus CurrentStatus { get; set; } = AgentStatus.Inactive;
    [Id(3)] public DateTimeOffset LastPollAt { get; set; }
}
