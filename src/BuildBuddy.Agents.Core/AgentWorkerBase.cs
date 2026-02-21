using System.Diagnostics;
using BuildBuddy.Agents.Core.Heartbeat;
using BuildBuddy.Agents.Core.Heartbeat.Models;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Core.Skills;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BuildBuddy.Agents.Core;

public abstract class AgentWorkerBase : BackgroundService
{
    private readonly IHeartbeatService _heartbeatService;
    protected readonly SkillRegistry SkillRegistry;
    private readonly SkillWatcher _skillWatcher;
    protected readonly ILogger Logger;
    protected readonly AgentWorkerOptions Options;

    protected AgentWorkerBase(
        AgentWorkerOptions options,
        IHeartbeatService heartbeatService,
        SkillRegistry skillRegistry,
        SkillWatcher skillWatcher,
        ILogger logger)
    {
        Options = options;
        _heartbeatService = heartbeatService;
        SkillRegistry = skillRegistry;
        _skillWatcher = skillWatcher;
        Logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await SkillRegistry.LoadFromDirectoryAsync(Options.AgentId, Options.SkillsPath, stoppingToken);
        _skillWatcher.Start();

        Logger.LogInformation("Agent {AgentId} starting poll loop.", Options.AgentId);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _heartbeatService.RecordAsync(
                    Options.AgentId,
                    AgentStatus.Active,
                    queueDepth: 0,
                    stoppingToken);

                AgentTelemetry.HeartbeatEmitted.Add(1,
                    new KeyValuePair<string, object?>("agent.id", Options.AgentId));

                using var pollActivity = AgentTelemetry.ActivitySource.StartActivity(
                    "agent.poll_cycle",
                    ActivityKind.Internal);
                pollActivity?.SetTag("agent.id", Options.AgentId);
                pollActivity?.SetTag("agent.type", GetType().Name);

                await RunPollCycleAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex,
                    "Agent {AgentId} poll cycle failed. Retrying in {RetryDelay}.",
                    Options.AgentId, Options.RetryDelay);

                await _heartbeatService.RecordAsync(
                    Options.AgentId,
                    AgentStatus.Error,
                    queueDepth: 0,
                    stoppingToken);

                try
                {
                    await Task.Delay(Options.RetryDelay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                continue;
            }

            try
            {
                await Task.Delay(Options.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        Logger.LogInformation("Agent {AgentId} stopping.", Options.AgentId);
    }

    protected abstract Task RunPollCycleAsync(CancellationToken cancellationToken);
}
