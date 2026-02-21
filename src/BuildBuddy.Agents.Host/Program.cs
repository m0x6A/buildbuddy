using BuildBuddy.Agents.Core.Alerting;
using BuildBuddy.Agents.Core.Grains;
using BuildBuddy.Agents.Core.Heartbeat.Models;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Core.Skills;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

// ─── Configuration ─────────────────────────────────────────────────────────
var dataPath = cfg["DataPath"] ?? "data";
Directory.CreateDirectory(dataPath);

var alertingSection = cfg.GetSection("Alerting");
var alertDestination = new AlertDestination
{
    Type = Enum.TryParse<AlertDestinationType>(alertingSection["Type"], out var alertType)
        ? alertType
        : AlertDestinationType.Webhook,
    Endpoint = alertingSection["Destination"] ?? string.Empty
};

// ─── Orleans Silo ─────────────────────────────────────────────────────────
builder.Host.UseOrleans(silo =>
{
    silo.UseLocalhostClustering()
        .AddMemoryGrainStorage("Default")
        .UseInMemoryReminderService()
        .Configure<Orleans.Configuration.ClusterOptions>(o =>
        {
            o.ClusterId = "buildbuddy-cluster";
            o.ServiceId = "BuildBuddy.Agents";
        });
});

// ─── Named Options for each agent ─────────────────────────────────────────
builder.Services.Configure<AgentWorkerOptions>("manager", cfg.GetSection("Agents:Manager"));
builder.Services.Configure<AgentWorkerOptions>("developer", cfg.GetSection("Agents:Developer"));

// ─── Core Services ─────────────────────────────────────────────────────────
builder.Services.AddHttpClient<AlertService>();
builder.Services.AddSingleton<IAlertService>(sp =>
    new AlertService(
        sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(AlertService)),
        sp.GetRequiredService<ILogger<AlertService>>()));

builder.Services.AddSingleton(alertDestination);

// ─── Skill Loading ─────────────────────────────────────────────────────────
builder.Services.AddSingleton<SkillLoader>();

// ─── Skill Sync Service (still runs the HTTP sync logic; grain drives the timer) ──
var skillSyncOpts = cfg.GetSection("SkillSync").Get<SkillSyncOptions>()
    ?? new SkillSyncOptions();
if (string.IsNullOrEmpty(skillSyncOpts.LocalSkillsPath))
    skillSyncOpts.LocalSkillsPath = Path.Combine(dataPath, "synced-skills");

builder.Services.AddHttpClient<SkillSyncService>();
builder.Services.AddSingleton<SkillSyncService>(sp =>
    new SkillSyncService(
        sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(SkillSyncService)),
        skillSyncOpts,
        sp.GetRequiredService<ILogger<SkillSyncService>>()));
builder.Services.AddSingleton<ISkillSyncService>(sp => sp.GetRequiredService<SkillSyncService>());

// ─── Skill Watcher Service ─────────────────────────────────────────────────
builder.Services.AddSingleton<SkillWatcherService>(sp =>
{
    var managerOpts = cfg.GetSection("Agents:Manager").Get<AgentWorkerOptions>()
        ?? new AgentWorkerOptions { AgentId = "manager" };
    var developerOpts = cfg.GetSection("Agents:Developer").Get<AgentWorkerOptions>()
        ?? new AgentWorkerOptions { AgentId = "developer" };

    var targets = new (string AgentId, string SkillsPath)[]
    {
        ("manager", managerOpts.SkillsPath),
        ("developer", developerOpts.SkillsPath)
    };

    return new SkillWatcherService(
        sp.GetRequiredService<IGrainFactory>(),
        targets,
        sp.GetRequiredService<ILogger<SkillWatcherService>>());
});

builder.Services.AddHostedService(sp => sp.GetRequiredService<SkillWatcherService>());

// ─── Build ─────────────────────────────────────────────────────────────────
var app = builder.Build();

// ─── Activate agent grains on startup ─────────────────────────────────────
app.Lifetime.ApplicationStarted.Register(() =>
{
    _ = Task.Run(async () =>
    {
        try
        {
            var gf = app.Services.GetRequiredService<IGrainFactory>();
            await gf.GetGrain<IManagerAgentGrain>("manager").ActivateAsync();
            await gf.GetGrain<IDeveloperAgentGrain>("developer").ActivateAsync();
        }
        catch (Exception ex)
        {
            var logger = app.Services.GetRequiredService<ILogger<Program>>();
            logger.LogError(ex, "Failed to activate agent grains on startup.");
        }
    });
});

// ─── Status API ────────────────────────────────────────────────────────────
app.MapGet("/agents/status", async (IGrainFactory gf) =>
{
    var ids = new[] { "manager", "developer" };
    var agentStatuses = new List<object>();
    var now = DateTimeOffset.UtcNow;

    foreach (var id in ids)
    {
        var hbGrain = gf.GetGrain<IHeartbeatGrain>(id);
        var record = await hbGrain.GetLatestAsync();
        agentStatuses.Add(new
        {
            agentId = id,
            displayName = id == "manager" ? "Manager Agent" : "Developer Agent",
            status = record?.Status.ToString() ?? AgentStatus.Inactive.ToString(),
            lastHeartbeat = record?.Timestamp,
            taskQueueDepth = record?.TaskQueueDepth ?? 0,
            sequenceNumber = record?.SequenceNumber ?? 0
        });
    }

    return Results.Ok(new { queriedAt = now, agents = agentStatuses });
});

app.MapGet("/agents/{agentId}/status", async (string agentId, IGrainFactory gf) =>
{
    var hbGrain = gf.GetGrain<IHeartbeatGrain>(agentId);
    var record = await hbGrain.GetLatestAsync();
    if (record is null)
    {
        return Results.NotFound(new
        {
            error = "AgentNotFound",
            message = $"No agent with ID '{agentId}' is registered"
        });
    }

    return Results.Ok(new
    {
        agentId = record.AgentId,
        status = record.Status.ToString(),
        lastHeartbeat = record.Timestamp,
        taskQueueDepth = record.TaskQueueDepth,
        sequenceNumber = record.SequenceNumber
    });
});

app.MapGet("/health", () => Results.Ok(new { status = "Healthy", timestamp = DateTimeOffset.UtcNow }));

app.Run();

// Expose for integration tests
public partial class Program { }
