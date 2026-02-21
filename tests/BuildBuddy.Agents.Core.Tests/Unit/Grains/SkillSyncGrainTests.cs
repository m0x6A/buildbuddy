using BuildBuddy.Agents.Core.Grains;
using FluentAssertions;
using Orleans.TestingHost;

namespace BuildBuddy.Agents.Core.Tests.Unit.Grains;

public class SkillSyncGrainTests : IAsyncLifetime
{
    private TestCluster _cluster = null!;

    public async Task InitializeAsync()
    {
        var builder = new TestClusterBuilder();
        builder.AddSiloBuilderConfigurator<TestSiloConfigurator>();
        _cluster = builder.Build();
        await _cluster.DeployAsync();
    }

    public async Task DisposeAsync()
    {
        await _cluster.StopAllSilosAsync();
        _cluster.Dispose();
    }

    [Fact]
    public async Task GetLastSyncAtAsync_BeforeSync_ReturnsDefault()
    {
        var grain = _cluster.GrainFactory.GetGrain<ISkillSyncGrain>($"ss-test-{Guid.NewGuid():N}");

        var lastSync = await grain.GetLastSyncAtAsync();

        lastSync.Should().Be(DateTimeOffset.MinValue);
    }

    [Fact]
    public async Task SyncNowAsync_CallsServiceAndUpdatesState()
    {
        // The TestSiloConfigurator registers a mock ISkillSyncService that returns 0
        var grain = _cluster.GrainFactory.GetGrain<ISkillSyncGrain>($"ss-test-{Guid.NewGuid():N}");

        var count = await grain.SyncNowAsync();

        count.Should().Be(0); // mock returns 0

        var lastSync = await grain.GetLastSyncAtAsync();
        lastSync.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
    }

}
