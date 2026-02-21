using BuildBuddy.Agents.Core.Grains;
using FluentAssertions;
using Orleans.TestingHost;

namespace BuildBuddy.Agents.Core.Tests.Unit.Grains;

public class SkillRegistryGrainTests : IAsyncLifetime
{
    private TestCluster _cluster = null!;
    private string _tempDir = string.Empty;

    private const string ValidSkillContent = """
        ---
        name: test-skill
        description: A test skill for grain testing.
        ---
        # Test Skill
        Instructions for the test skill.
        """;

    public async Task InitializeAsync()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"grain-skill-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        var builder = new TestClusterBuilder();
        builder.AddSiloBuilderConfigurator<TestSiloConfigurator>();
        _cluster = builder.Build();
        await _cluster.DeployAsync();
    }

    public async Task DisposeAsync()
    {
        await _cluster.StopAllSilosAsync();
        _cluster.Dispose();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public async Task GetAllAsync_WithNoSkills_ReturnsEmpty()
    {
        var grain = _cluster.GrainFactory.GetGrain<ISkillRegistryGrain>($"sr-test-{Guid.NewGuid():N}");

        var skills = await grain.GetAllAsync();

        skills.Should().BeEmpty();
    }

    [Fact]
    public async Task LoadFromDirectoryAsync_LoadsSkills()
    {
        var grain = _cluster.GrainFactory.GetGrain<ISkillRegistryGrain>($"sr-test-{Guid.NewGuid():N}");

        var skillDir = Path.Combine(_tempDir, "test-skill");
        Directory.CreateDirectory(skillDir);
        await File.WriteAllTextAsync(Path.Combine(skillDir, "SKILL.md"), ValidSkillContent);

        await grain.LoadFromDirectoryAsync(_tempDir);

        var skills = await grain.GetAllAsync();
        skills.Should().HaveCount(1);
        skills[0].Name.Should().Be("test-skill");
    }

    [Fact]
    public async Task ReloadAsync_ReflectsNewSkills()
    {
        var grain = _cluster.GrainFactory.GetGrain<ISkillRegistryGrain>($"sr-test-{Guid.NewGuid():N}");
        await grain.LoadFromDirectoryAsync(_tempDir);

        // Add a skill file
        var skillDir = Path.Combine(_tempDir, "test-skill");
        Directory.CreateDirectory(skillDir);
        await File.WriteAllTextAsync(Path.Combine(skillDir, "SKILL.md"), ValidSkillContent);

        await grain.ReloadAsync();

        var skills = await grain.GetAllAsync();
        skills.Should().Contain(s => s.Name == "test-skill");
    }

    [Fact]
    public async Task GetByNameAsync_ReturnsSkillOrNull()
    {
        var grain = _cluster.GrainFactory.GetGrain<ISkillRegistryGrain>($"sr-test-{Guid.NewGuid():N}");

        var skillDir = Path.Combine(_tempDir, "test-skill");
        Directory.CreateDirectory(skillDir);
        await File.WriteAllTextAsync(Path.Combine(skillDir, "SKILL.md"), ValidSkillContent);
        await grain.LoadFromDirectoryAsync(_tempDir);

        var found = await grain.GetByNameAsync("test-skill");
        found.Should().NotBeNull();
        found!.Name.Should().Be("test-skill");

        var notFound = await grain.GetByNameAsync("no-such-skill");
        notFound.Should().BeNull();
    }
}
