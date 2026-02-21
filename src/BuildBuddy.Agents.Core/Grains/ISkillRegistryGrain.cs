using BuildBuddy.Agents.Core.Skills;

namespace BuildBuddy.Agents.Core.Grains;

public interface ISkillRegistryGrain : IGrainWithStringKey
{
    Task LoadFromDirectoryAsync(string skillsPath);
    Task ReloadAsync();
    Task<IReadOnlyList<SkillDefinition>> GetAllAsync();
    Task<SkillDefinition?> GetByNameAsync(string name);
}
