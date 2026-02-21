using BuildBuddy.Agents.Core.Skills;
using FluentAssertions;
using NSubstitute;

namespace BuildBuddy.Agents.Core.Tests.Unit.Skills;

public class SkillRegistryTests : IDisposable
{
    private readonly string _tempDir;

    public SkillRegistryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"registry-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    private void CreateSkillFile(string skillName, string description = "Test skill.")
    {
        var skillDir = Path.Combine(_tempDir, skillName);
        Directory.CreateDirectory(skillDir);
        File.WriteAllText(Path.Combine(skillDir, "SKILL.md"), $"""
            ---
            name: {skillName}
            description: {description}
            ---
            Body for {skillName}.
            """);
    }

    [Fact]
    public async Task LoadFromDirectoryAsync_ValidSkillsDir_ReturnsAllSkills()
    {
        CreateSkillFile("skill-one", "First skill.");
        CreateSkillFile("skill-two", "Second skill.");

        var registry = new SkillRegistry(new SkillLoader());
        await registry.LoadFromDirectoryAsync("manager", _tempDir, CancellationToken.None);

        var skills = registry.GetAll();
        skills.Should().HaveCount(2);
        skills.Should().Contain(s => s.Name == "skill-one");
        skills.Should().Contain(s => s.Name == "skill-two");
    }

    [Fact]
    public async Task ReloadAsync_AfterFileUpdate_ReturnsUpdatedSkill()
    {
        CreateSkillFile("my-skill", "Original description.");
        var registry = new SkillRegistry(new SkillLoader());
        await registry.LoadFromDirectoryAsync("manager", _tempDir, CancellationToken.None);

        // Update the file
        var skillDir = Path.Combine(_tempDir, "my-skill");
        File.WriteAllText(Path.Combine(skillDir, "SKILL.md"), """
            ---
            name: my-skill
            description: Updated description.
            ---
            Updated body.
            """);

        await registry.ReloadAsync(CancellationToken.None);

        var skills = registry.GetAll();
        skills.Should().Contain(s => s.Description == "Updated description.");
    }

    [Fact]
    public async Task GetAll_EmptyDirectory_ReturnsEmptyList()
    {
        var registry = new SkillRegistry(new SkillLoader());
        await registry.LoadFromDirectoryAsync("manager", _tempDir, CancellationToken.None);

        registry.GetAll().Should().BeEmpty();
    }

    [Fact]
    public async Task GetAll_ConcurrentAccess_DoesNotThrow()
    {
        CreateSkillFile("concurrent-skill");
        var registry = new SkillRegistry(new SkillLoader());
        await registry.LoadFromDirectoryAsync("manager", _tempDir, CancellationToken.None);

        var tasks = Enumerable.Range(0, 20)
            .Select(_ => Task.Run(() => registry.GetAll().ToList()))
            .ToArray();

        var act = () => Task.WhenAll(tasks);
        await act.Should().NotThrowAsync();
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);
}
