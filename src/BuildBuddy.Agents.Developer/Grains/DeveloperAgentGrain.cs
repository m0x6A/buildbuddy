using System.Diagnostics;
using BuildBuddy.Agents.Core;
using BuildBuddy.Agents.Core.Grains;
using BuildBuddy.Agents.Core.Heartbeat.Models;
using BuildBuddy.Agents.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans;
using Orleans.Runtime;

namespace BuildBuddy.Agents.Developer.Grains;

public sealed class DeveloperAgentGrain : Grain, IDeveloperAgentGrain, IRemindable
{
    private readonly IPersistentState<DeveloperAgentState> _state;
    private readonly IOptionsMonitor<AgentWorkerOptions> _optionsMonitor;
    private readonly ILogger<DeveloperAgentGrain> _logger;

    public DeveloperAgentGrain(
        [PersistentState("developerAgent", "Default")] IPersistentState<DeveloperAgentState> state,
        IOptionsMonitor<AgentWorkerOptions> optionsMonitor,
        ILogger<DeveloperAgentGrain> logger)
    {
        _state = state;
        _optionsMonitor = optionsMonitor;
        _logger = logger;
    }

    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        var agentId = this.GetPrimaryKeyString();
        var options = _optionsMonitor.Get(agentId);

        var pollInterval = options.PollInterval > TimeSpan.Zero
            ? options.PollInterval
            : TimeSpan.FromSeconds(60);
        var heartbeatInterval = options.HeartbeatInterval > TimeSpan.Zero
            ? options.HeartbeatInterval
            : TimeSpan.FromSeconds(30);

        // Configure the associated heartbeat grain
        var hbGrain = GrainFactory.GetGrain<IHeartbeatGrain>(agentId);
        await hbGrain.ConfigureAsync(
            string.IsNullOrEmpty(options.DisplayName) ? "Developer Agent" : options.DisplayName,
            heartbeatInterval,
            options.MissedHeartbeatThreshold > 0 ? options.MissedHeartbeatThreshold : 3);

        // Record an initial heartbeat immediately on activation so the status endpoint
        // returns Active right away (reminders fire on a ≥1-minute cadence)
        await hbGrain.RecordAsync(AgentStatus.Active, 0);
        _state.State.CurrentStatus = AgentStatus.Active;
        await _state.WriteStateAsync();

        // dueTime = Zero so the first tick fires immediately
        await this.RegisterOrUpdateReminder("poll-cycle", TimeSpan.Zero, pollInterval);
        await this.RegisterOrUpdateReminder("heartbeat", TimeSpan.Zero, heartbeatInterval);

        await base.OnActivateAsync(cancellationToken);
    }

    public Task ActivateAsync() => Task.CompletedTask;

    public Task<AgentStatus> GetStatusAsync()
        => Task.FromResult(_state.State.CurrentStatus);

    public async Task<HeartbeatRecord?> GetHeartbeatAsync()
    {
        var hbGrain = GrainFactory.GetGrain<IHeartbeatGrain>(this.GetPrimaryKeyString());
        return await hbGrain.GetLatestAsync();
    }

    public async Task ReceiveReminder(string reminderName, TickStatus status)
    {
        switch (reminderName)
        {
            case "poll-cycle":
                await RunPollCycleAsync();
                break;
            case "heartbeat":
                await RecordHeartbeatAsync();
                break;
        }
    }

    private async Task RecordHeartbeatAsync()
    {
        var agentId = this.GetPrimaryKeyString();
        var hbGrain = GrainFactory.GetGrain<IHeartbeatGrain>(agentId);
        await hbGrain.RecordAsync(_state.State.CurrentStatus, 0);

        AgentTelemetry.HeartbeatEmitted.Add(1,
            new KeyValuePair<string, object?>("agent.id", agentId));
    }

    private async Task RunPollCycleAsync()
    {
        var agentId = this.GetPrimaryKeyString();

        using var activity = AgentTelemetry.ActivitySource.StartActivity(
            "agent.poll_cycle", ActivityKind.Internal);
        activity?.SetTag("agent.id", agentId);
        activity?.SetTag("agent.type", nameof(DeveloperAgentGrain));

        _state.State.LastPollAt = DateTimeOffset.UtcNow;
        _state.State.CurrentStatus = AgentStatus.Active;

        _logger.LogDebug("DeveloperAgentGrain poll cycle running. AgentId={AgentId}", agentId);

        await _state.WriteStateAsync();
    }
}
