using System.ComponentModel;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Core.Skills;

public sealed class SkillFetchTool
{
    private readonly ISkillSyncService _skillSyncService;

    public SkillFetchTool(ISkillSyncService skillSyncService)
    {
        _skillSyncService = skillSyncService;
    }

    [KernelFunction("fetch_remote_skills")]
    [Description("Triggers an immediate sync of remote skills from the configured source. Returns count of updated skills.")]
    public async Task<int> FetchAsync(CancellationToken cancellationToken)
    {
        return await _skillSyncService.SyncNowAsync(cancellationToken);
    }
}
