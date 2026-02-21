namespace BuildBuddy.Agents.Core.Skills;

public interface ISkillSyncService
{
    Task<int> SyncNowAsync(CancellationToken cancellationToken);
}
