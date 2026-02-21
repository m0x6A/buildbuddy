using BuildBuddy.Agents.Core.Heartbeat.Models;

namespace BuildBuddy.Agents.Core.Grains;

public interface IDeveloperAgentGrain : IGrainWithStringKey
{
    Task ActivateAsync();
    Task<AgentStatus> GetStatusAsync();
    Task<HeartbeatRecord?> GetHeartbeatAsync();
}
