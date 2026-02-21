using BuildBuddy.Agents.Core.Skills;
using FluentAssertions;
using NSubstitute;

namespace BuildBuddy.Agents.Core.Tests.Unit.Skills;

public class SkillWatcherTests : IDisposable
{
    private readonly string _tempDir;

    public SkillWatcherTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"watcher-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task FileChange_TriggersReload_WithinDebounceWindow()
    {
        var reloadCalled = false;
        Task OnReload(CancellationToken ct)
        {
            reloadCalled = true;
            return Task.CompletedTask;
        }

        using var watcher = new SkillWatcher(_tempDir, OnReload, debounceMs: 100);
        watcher.Start();

        // Create a file to trigger the watcher
        var skillDir = Path.Combine(_tempDir, "test-skill");
        Directory.CreateDirectory(skillDir);
        await File.WriteAllTextAsync(Path.Combine(skillDir, "SKILL.md"), "---\nname: test-skill\ndescription: x\n---\nBody.");

        // Wait for debounce + processing
        await Task.Delay(500);

        reloadCalled.Should().BeTrue();
    }

    [Fact]
    public void Dispose_StopsWatching_NoFurtherCallbacks()
    {
        var callCount = 0;
        Task OnReload(CancellationToken ct)
        { callCount++; return Task.CompletedTask; }

        var watcher = new SkillWatcher(_tempDir, OnReload, debounceMs: 50);
        watcher.Start();
        watcher.Dispose();

        // Any file change after dispose should not trigger reload
        Directory.CreateDirectory(Path.Combine(_tempDir, "post-dispose"));
        Thread.Sleep(200);

        callCount.Should().Be(0);
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);
}
