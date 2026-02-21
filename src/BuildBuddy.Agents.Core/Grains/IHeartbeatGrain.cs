using BuildBuddy.Agents.Core.Heartbeat.Models;

namespace BuildBuddy.Agents.Core.Grains;

public interface IHeartbeatGrain : IGrainWithStringKey
{
    Task RecordAsync(AgentStatus status, int queueDepth);
    Task<HeartbeatRecord?> GetLatestAsync();
    Task ConfigureAsync(string displayName, TimeSpan heartbeatInterval, int missedHeartbeatThreshold);
}
