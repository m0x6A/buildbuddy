using BuildBuddy.Agents.Core;
using BuildBuddy.Agents.Core.Heartbeat;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Core.Skills;
using Microsoft.Extensions.Logging;

namespace BuildBuddy.Agents.Manager;

public sealed class ManagerAgentWorker : AgentWorkerBase
{
    private readonly ManagerAgent? _managerAgent;

    public ManagerAgentWorker(
        AgentWorkerOptions options,
        IHeartbeatService heartbeatService,
        SkillRegistry skillRegistry,
        SkillWatcher skillWatcher,
        ILogger<ManagerAgentWorker> logger,
        ManagerAgent? managerAgent = null)
        : base(options, heartbeatService, skillRegistry, skillWatcher, logger)
    {
        _managerAgent = managerAgent;
    }

    protected override async Task RunPollCycleAsync(CancellationToken cancellationToken)
    {
        if (_managerAgent is not null)
            await _managerAgent.RunEmailCycleAsync(cancellationToken);
        else
            Logger.LogDebug("Manager poll cycle — skill count: {Count}", SkillRegistry.GetAll().Count);
    }
}
