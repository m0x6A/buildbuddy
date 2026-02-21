using System.Collections.Concurrent;
using BuildBuddy.Agents.Core.Alerting;
using BuildBuddy.Agents.Core.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BuildBuddy.Agents.Core.Heartbeat;

public sealed class HeartbeatMonitor : BackgroundService
{
    private readonly IReadOnlyList<AgentWorkerOptions> _agentOptions;
    private readonly IHeartbeatService _heartbeatService;
    private readonly IAlertService _alertService;
    private readonly AlertDestination _alertDestination;
    private readonly ILogger<HeartbeatMonitor> _logger;
    private readonly ConcurrentDictionary<string, int> _missCountByAgent = new();
    private readonly ConcurrentDictionary<string, bool> _alertSentByAgent = new();

    public HeartbeatMonitor(
        IEnumerable<AgentWorkerOptions> agentOptions,
        IHeartbeatService heartbeatService,
        IAlertService alertService,
        AlertDestination alertDestination,
        ILogger<HeartbeatMonitor> logger)
    {
        _agentOptions = [.. agentOptions];
        _heartbeatService = heartbeatService;
        _alertService = alertService;
        _alertDestination = alertDestination;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Use the smallest heartbeat interval across all agents for poll frequency
        var pollInterval = _agentOptions.Count > 0
            ? _agentOptions.Min(o => o.HeartbeatInterval)
            : TimeSpan.FromMinutes(1);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(pollInterval, stoppingToken);
                await CheckAllAgentsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "HeartbeatMonitor encountered an error during check cycle.");
            }
        }
    }

    public async Task CheckAllAgentsAsync(CancellationToken cancellationToken)
    {
        foreach (var options in _agentOptions)
            await CheckAgentAsync(options, cancellationToken);
    }

    private async Task CheckAgentAsync(AgentWorkerOptions options, CancellationToken cancellationToken)
    {
        var latest = await _heartbeatService.GetLatestAsync(options.AgentId, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var isMissed = latest is null
            || (now - latest.Timestamp) > options.HeartbeatInterval;

        if (!isMissed)
        {
            // Reset miss count when heartbeat is current
            _missCountByAgent[options.AgentId] = 0;
            _alertSentByAgent[options.AgentId] = false;
            return;
        }

        var missCount = _missCountByAgent.AddOrUpdate(options.AgentId, 1, (_, prev) => prev + 1);

        _logger.LogWarning(
            "Agent {AgentId} missed heartbeat {MissCount}/{Threshold}. Last seen: {LastHeartbeat}",
            options.AgentId, missCount, options.MissedHeartbeatThreshold,
            latest?.Timestamp.ToString("O") ?? "never");

        if (missCount >= options.MissedHeartbeatThreshold
            && !_alertSentByAgent.GetValueOrDefault(options.AgentId))
        {
            _alertSentByAgent[options.AgentId] = true;

            var payload = new AlertPayload
            {
                AlertType = AlertType.MissedHeartbeat,
                Severity = AlertSeverity.High,
                AgentId = options.AgentId,
                AgentDisplayName = options.DisplayName,
                TriggeredAt = now,
                Details = new AlertDetails
                {
                    MissedHeartbeatCount = missCount,
                    LastHeartbeat = latest?.Timestamp ?? DateTimeOffset.MinValue,
                    HeartbeatInterval = options.HeartbeatInterval,
                    TaskQueueDepthAtLastHeartbeat = latest?.TaskQueueDepth ?? 0
                },
                SuggestedAction = "Check agent logs and verify the host process is running. The agent will attempt automatic recovery."
            };

            await _alertService.SendAsync(payload, _alertDestination, cancellationToken);
        }
    }
}
