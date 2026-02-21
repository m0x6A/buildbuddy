using BuildBuddy.Agents.Core.Heartbeat.Models;

namespace BuildBuddy.Agents.Core.Heartbeat;

public interface IHeartbeatService
{
    Task RecordAsync(string agentId, AgentStatus status, int queueDepth, CancellationToken cancellationToken);
    Task<HeartbeatRecord?> GetLatestAsync(string agentId, CancellationToken cancellationToken);
    IReadOnlyList<string> RegisteredAgentIds { get; }
}
