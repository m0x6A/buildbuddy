namespace BuildBuddy.Agents.Core.Grains;

public interface ISkillSyncGrain : IGrainWithStringKey
{
    Task<int> SyncNowAsync();
    Task<DateTimeOffset> GetLastSyncAtAsync();
}
