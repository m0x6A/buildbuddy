using System.Diagnostics;
using BuildBuddy.Agents.Core.Alerting;
using BuildBuddy.Agents.Core.Heartbeat.Models;
using Microsoft.Extensions.Logging;
using Orleans;
using Orleans.Runtime;

namespace BuildBuddy.Agents.Core.Grains;

public sealed class HeartbeatGrain : Grain, IHeartbeatGrain, IRemindable
{
    private readonly IPersistentState<HeartbeatGrainState> _state;
    private readonly IAlertService _alertService;
    private readonly AlertDestination _alertDestination;
    private readonly ILogger<HeartbeatGrain> _logger;

    public HeartbeatGrain(
        [PersistentState("heartbeat", "Default")] IPersistentState<HeartbeatGrainState> state,
        IAlertService alertService,
        AlertDestination alertDestination,
        ILogger<HeartbeatGrain> logger)
    {
        _state = state;
        _alertService = alertService;
        _alertDestination = alertDestination;
        _logger = logger;
    }

    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _state.State.AgentId = this.GetPrimaryKeyString();
        var interval = _state.State.HeartbeatInterval > TimeSpan.Zero
            ? _state.State.HeartbeatInterval
            : TimeSpan.FromSeconds(60);
        await this.RegisterOrUpdateReminder("monitor", interval, interval);
        await base.OnActivateAsync(cancellationToken);
    }

    public async Task RecordAsync(AgentStatus status, int queueDepth)
    {
        _state.State.SequenceNumber++;
        _state.State.Latest = new HeartbeatRecord
        {
            AgentId = _state.State.AgentId,
            Timestamp = DateTimeOffset.UtcNow,
            Status = status,
            TaskQueueDepth = queueDepth,
            SequenceNumber = _state.State.SequenceNumber
        };
        _state.State.MissCount = 0;
        _state.State.AlertSent = false;
        await _state.WriteStateAsync();
    }

    public Task<HeartbeatRecord?> GetLatestAsync()
        => Task.FromResult(_state.State.Latest);

    public async Task ConfigureAsync(string displayName, TimeSpan heartbeatInterval, int missedHeartbeatThreshold)
    {
        _state.State.AgentDisplayName = displayName;
        _state.State.HeartbeatInterval = heartbeatInterval;
        _state.State.MissedHeartbeatThreshold = missedHeartbeatThreshold;
        await _state.WriteStateAsync();
        await this.RegisterOrUpdateReminder("monitor", heartbeatInterval, heartbeatInterval);
    }

    public async Task ReceiveReminder(string reminderName, TickStatus status)
    {
        if (reminderName != "monitor")
            return;

        var now = DateTimeOffset.UtcNow;
        var latest = _state.State.Latest;
        var interval = _state.State.HeartbeatInterval > TimeSpan.Zero
            ? _state.State.HeartbeatInterval
            : TimeSpan.FromSeconds(60);

        var isMissed = latest is null || (now - latest.Timestamp) > interval;

        if (!isMissed)
        {
            _state.State.MissCount = 0;
            _state.State.AlertSent = false;
            await _state.WriteStateAsync();
            return;
        }

        _state.State.MissCount++;
        _logger.LogWarning(
            "Agent {AgentId} missed heartbeat {MissCount}/{Threshold}. Last seen: {LastHeartbeat}",
            _state.State.AgentId, _state.State.MissCount, _state.State.MissedHeartbeatThreshold,
            latest?.Timestamp.ToString("O") ?? "never");

        if (_state.State.MissCount >= _state.State.MissedHeartbeatThreshold
            && !_state.State.AlertSent)
        {
            _state.State.AlertSent = true;

            var payload = new AlertPayload
            {
                AlertType = AlertType.MissedHeartbeat,
                Severity = AlertSeverity.High,
                AgentId = _state.State.AgentId,
                AgentDisplayName = _state.State.AgentDisplayName,
                TriggeredAt = now,
                Details = new AlertDetails
                {
                    MissedHeartbeatCount = _state.State.MissCount,
                    LastHeartbeat = latest?.Timestamp ?? DateTimeOffset.MinValue,
                    HeartbeatInterval = interval,
                    TaskQueueDepthAtLastHeartbeat = latest?.TaskQueueDepth ?? 0
                },
                SuggestedAction = "Check agent logs and verify the host process is running. The agent will attempt automatic recovery."
            };

            await _alertService.SendAsync(payload, _alertDestination, CancellationToken.None);
        }

        await _state.WriteStateAsync();
    }
}
