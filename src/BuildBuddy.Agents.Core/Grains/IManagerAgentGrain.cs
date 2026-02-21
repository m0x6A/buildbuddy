using BuildBuddy.Agents.Core.Heartbeat.Models;

namespace BuildBuddy.Agents.Core.Grains;

public interface IManagerAgentGrain : IGrainWithStringKey
{
    Task ActivateAsync();
    Task<AgentStatus> GetStatusAsync();
    Task<HeartbeatRecord?> GetHeartbeatAsync();
}
