using BuildBuddy.Agents.Core.Grains;
using BuildBuddy.Agents.Core.Heartbeat.Models;
using FluentAssertions;
using Orleans.TestingHost;

namespace BuildBuddy.Agents.Developer.Tests.Unit.Grains;

public class DeveloperAgentGrainTests : IAsyncLifetime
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
    public async Task ActivateAsync_DoesNotThrow()
    {
        var grain = _cluster.GrainFactory.GetGrain<IDeveloperAgentGrain>("developer");

        var act = async () => await grain.ActivateAsync();

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task GetStatusAsync_AfterActivate_ReturnsStatus()
    {
        var grain = _cluster.GrainFactory.GetGrain<IDeveloperAgentGrain>("developer");
        await grain.ActivateAsync();

        var status = await grain.GetStatusAsync();

        status.Should().BeOneOf(AgentStatus.Inactive, AgentStatus.Active);
    }

    [Fact]
    public async Task GetHeartbeatAsync_AfterActivate_ReturnsInitialHeartbeat()
    {
        var grain = _cluster.GrainFactory.GetGrain<IDeveloperAgentGrain>($"developer-{Guid.NewGuid():N}");

        // Grain records an initial heartbeat on OnActivateAsync
        var hb = await grain.GetHeartbeatAsync();

        hb.Should().NotBeNull();
        hb!.Status.Should().Be(AgentStatus.Active);
    }

}
