using System.Collections.Concurrent;
using BuildBuddy.Agents.Core;

namespace BuildBuddy.Agents.Core.Skills;

public sealed class SkillRegistry
{
    private readonly SkillLoader _loader;
    private readonly ConcurrentDictionary<string, SkillDefinition> _skills = new();
    private string _agentId = string.Empty;
    private string _skillsPath = string.Empty;

    public SkillRegistry(SkillLoader loader)
    {
        _loader = loader;
    }

    public async Task LoadFromDirectoryAsync(
        string agentId,
        string skillsPath,
        CancellationToken cancellationToken)
    {
        _agentId = agentId;
        _skillsPath = skillsPath;
        await LoadInternalAsync(cancellationToken);
    }

    public async Task ReloadAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_skillsPath))
            return;

        _skills.Clear();
        await LoadInternalAsync(cancellationToken);

        AgentTelemetry.SkillReloaded.Add(1,
            new KeyValuePair<string, object?>("agent.id", _agentId));
    }

    public IReadOnlyList<SkillDefinition> GetAll() =>
        _skills.Values.OrderBy(s => s.Name).ToList();

    public SkillDefinition? GetByName(string name) =>
        _skills.TryGetValue(name, out var skill) ? skill : null;

    private async Task LoadInternalAsync(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(_skillsPath))
            return;

        var skillFiles = Directory.GetFiles(_skillsPath, "SKILL.md", SearchOption.AllDirectories);

        var loadTasks = skillFiles.Select(async filePath =>
        {
            try
            {
                var skill = await _loader.LoadAsync(_agentId, filePath, cancellationToken);
                _skills[skill.Name] = skill;
            }
            catch (ArgumentException)
            {
                // Skip invalid skill files — log in production
            }
        });

        await Task.WhenAll(loadTasks);
    }
}
