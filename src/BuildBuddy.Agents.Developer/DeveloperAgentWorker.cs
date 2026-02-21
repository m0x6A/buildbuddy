using BuildBuddy.Agents.Core;
using BuildBuddy.Agents.Core.Heartbeat;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Core.Skills;
using Microsoft.Extensions.Logging;

namespace BuildBuddy.Agents.Developer;

public sealed class DeveloperAgentWorker : AgentWorkerBase
{
    private readonly DeveloperAgent? _developerAgent;

    public DeveloperAgentWorker(
        AgentWorkerOptions options,
        IHeartbeatService heartbeatService,
        SkillRegistry skillRegistry,
        SkillWatcher skillWatcher,
        ILogger<DeveloperAgentWorker> logger,
        DeveloperAgent? developerAgent = null)
        : base(options, heartbeatService, skillRegistry, skillWatcher, logger)
    {
        _developerAgent = developerAgent;
    }

    protected override async Task RunPollCycleAsync(CancellationToken cancellationToken)
    {
        if (_developerAgent is not null)
            await _developerAgent.RunIssueCycleAsync(cancellationToken);
        else
            Logger.LogDebug("Developer poll cycle — skill count: {Count}", SkillRegistry.GetAll().Count);
    }
}
