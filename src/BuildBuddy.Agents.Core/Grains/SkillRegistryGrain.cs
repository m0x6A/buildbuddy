using BuildBuddy.Agents.Core.Skills;
using Microsoft.Extensions.Logging;
using Orleans;
using Orleans.Runtime;

namespace BuildBuddy.Agents.Core.Grains;

public sealed class SkillRegistryGrain : Grain, ISkillRegistryGrain
{
    private readonly IPersistentState<SkillRegistryGrainState> _state;
    private readonly SkillLoader _loader;
    private readonly ILogger<SkillRegistryGrain> _logger;
    private readonly Dictionary<string, SkillDefinition> _skills = new();

    public SkillRegistryGrain(
        [PersistentState("skillRegistry", "Default")] IPersistentState<SkillRegistryGrainState> state,
        SkillLoader loader,
        ILogger<SkillRegistryGrain> logger)
    {
        _state = state;
        _loader = loader;
        _logger = logger;
    }

    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _state.State.AgentId = this.GetPrimaryKeyString();
        // Reload skills from disk if path is known (grain is reactivating)
        if (!string.IsNullOrEmpty(_state.State.SkillsPath))
            await LoadInternalAsync();
        await base.OnActivateAsync(cancellationToken);
    }

    public async Task LoadFromDirectoryAsync(string skillsPath)
    {
        _state.State.SkillsPath = skillsPath;
        _skills.Clear();
        await LoadInternalAsync();
        await _state.WriteStateAsync();
    }

    public async Task ReloadAsync()
    {
        if (string.IsNullOrEmpty(_state.State.SkillsPath))
            return;

        _skills.Clear();
        await LoadInternalAsync();

        AgentTelemetry.SkillReloaded.Add(1,
            new KeyValuePair<string, object?>("agent.id", _state.State.AgentId));
    }

    public Task<IReadOnlyList<SkillDefinition>> GetAllAsync()
        => Task.FromResult<IReadOnlyList<SkillDefinition>>(
            _skills.Values.OrderBy(s => s.Name).ToList());

    public Task<SkillDefinition?> GetByNameAsync(string name)
        => Task.FromResult(_skills.TryGetValue(name, out var skill) ? skill : null);

    private async Task LoadInternalAsync()
    {
        var skillsPath = _state.State.SkillsPath;
        if (!Directory.Exists(skillsPath))
            return;

        var skillFiles = Directory.GetFiles(skillsPath, "SKILL.md", SearchOption.AllDirectories);

        foreach (var filePath in skillFiles)
        {
            try
            {
                var skill = await _loader.LoadAsync(_state.State.AgentId, filePath, CancellationToken.None);
                _skills[skill.Name] = skill;
            }
            catch (ArgumentException ex)
            {
                _logger.LogDebug(ex, "Skipping invalid skill file at {FilePath}", filePath);
            }
        }
    }
}
