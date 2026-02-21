using BuildBuddy.Agents.Core.Alerting;
using BuildBuddy.Agents.Core.Skills;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Orleans.TestingHost;

namespace BuildBuddy.Agents.Core.Tests;

/// <summary>
/// Configures the in-process test silo for grain unit tests.
/// </summary>
public sealed class TestSiloConfigurator : ISiloConfigurator
{
    public void Configure(ISiloBuilder siloBuilder)
    {
        siloBuilder
            .AddMemoryGrainStorage("Default")
            .UseInMemoryReminderService()
            .ConfigureServices(services =>
            {
                // Alert service (no-op in tests)
                services.AddSingleton(Substitute.For<IAlertService>());

                // Alert destination (no-op endpoint)
                services.AddSingleton(new AlertDestination
                {
                    Type = AlertDestinationType.Webhook,
                    Endpoint = string.Empty
                });

                // Skill loading
                services.AddSingleton<SkillLoader>();

                // Skill sync service (no-op in tests)
                services.AddSingleton(Substitute.For<ISkillSyncService>());

                // Agent options (default values)
                services.Configure<BuildBuddy.Agents.Core.Models.AgentWorkerOptions>(
                    "manager", o =>
                    {
                        o.AgentId = "manager";
                        o.DisplayName = "Manager Agent";
                        o.HeartbeatInterval = TimeSpan.FromSeconds(60);
                        o.MissedHeartbeatThreshold = 3;
                        o.PollInterval = TimeSpan.FromSeconds(60);
                    });
                services.Configure<BuildBuddy.Agents.Core.Models.AgentWorkerOptions>(
                    "developer", o =>
                    {
                        o.AgentId = "developer";
                        o.DisplayName = "Developer Agent";
                        o.HeartbeatInterval = TimeSpan.FromSeconds(60);
                        o.MissedHeartbeatThreshold = 3;
                        o.PollInterval = TimeSpan.FromSeconds(60);
                    });

                services.AddLogging(b => b.AddConsole().SetMinimumLevel(LogLevel.Warning));
            });
    }
}
