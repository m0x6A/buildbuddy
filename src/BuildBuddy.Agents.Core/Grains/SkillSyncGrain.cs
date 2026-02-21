using BuildBuddy.Agents.Core.Skills;
using Microsoft.Extensions.Logging;
using Orleans;
using Orleans.Runtime;

namespace BuildBuddy.Agents.Core.Grains;

public sealed class SkillSyncGrain : Grain, ISkillSyncGrain, IRemindable
{
    private readonly IPersistentState<SkillSyncGrainState> _state;
    private readonly ISkillSyncService _syncService;
    private readonly ILogger<SkillSyncGrain> _logger;

    public SkillSyncGrain(
        [PersistentState("skillSync", "Default")] IPersistentState<SkillSyncGrainState> state,
        ISkillSyncService syncService,
        ILogger<SkillSyncGrain> logger)
    {
        _state = state;
        _syncService = syncService;
        _logger = logger;
    }

    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        await this.RegisterOrUpdateReminder("sync-cycle", TimeSpan.FromMinutes(30), TimeSpan.FromMinutes(30));
        await base.OnActivateAsync(cancellationToken);
    }

    public async Task<int> SyncNowAsync()
    {
        var count = await _syncService.SyncNowAsync(CancellationToken.None);
        _state.State.LastSyncAt = DateTimeOffset.UtcNow;
        _state.State.TotalSyncCount += count;
        await _state.WriteStateAsync();
        return count;
    }

    public Task<DateTimeOffset> GetLastSyncAtAsync()
        => Task.FromResult(_state.State.LastSyncAt);

    public async Task ReceiveReminder(string reminderName, TickStatus status)
    {
        if (reminderName == "sync-cycle")
        {
            _logger.LogInformation("SkillSyncGrain: running scheduled sync.");
            await SyncNowAsync();
        }
    }
}
