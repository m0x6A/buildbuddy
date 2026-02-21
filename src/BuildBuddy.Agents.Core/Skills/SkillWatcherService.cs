using BuildBuddy.Agents.Core.Grains;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Orleans;

namespace BuildBuddy.Agents.Core.Skills;

/// <summary>
/// BackgroundService that watches each agent's skills directory for file changes
/// and notifies the corresponding <see cref="ISkillRegistryGrain"/> to reload.
/// </summary>
public sealed class SkillWatcherService : BackgroundService
{
    private readonly IGrainFactory _grainFactory;
    private readonly IReadOnlyList<(string AgentId, string SkillsPath)> _watchTargets;
    private readonly ILogger<SkillWatcherService> _logger;
    private readonly int _debounceMs;
    private readonly List<AgentSkillWatcher> _watchers = [];

    public SkillWatcherService(
        IGrainFactory grainFactory,
        IEnumerable<(string AgentId, string SkillsPath)> watchTargets,
        ILogger<SkillWatcherService> logger,
        int debounceMs = 500)
    {
        _grainFactory = grainFactory;
        _watchTargets = [.. watchTargets];
        _logger = logger;
        _debounceMs = debounceMs;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        foreach (var (agentId, skillsPath) in _watchTargets)
        {
            if (string.IsNullOrWhiteSpace(skillsPath))
                continue;

            try
            {
                Directory.CreateDirectory(skillsPath);
                var watcher = new AgentSkillWatcher(agentId, skillsPath, _grainFactory, _logger, _debounceMs);
                watcher.Start();
                _watchers.Add(watcher);
                _logger.LogInformation("SkillWatcherService: watching {Path} for agent {AgentId}", skillsPath, agentId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "SkillWatcherService: failed to start watcher for agent {AgentId} at {Path}", agentId, skillsPath);
            }
        }

        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        foreach (var w in _watchers)
            w.Dispose();
        base.Dispose();
    }

    /// <summary>Watches a single agent's skills directory.</summary>
    private sealed class AgentSkillWatcher : IDisposable
    {
        private readonly string _agentId;
        private readonly IGrainFactory _grainFactory;
        private readonly ILogger _logger;
        private readonly int _debounceMs;
        private readonly FileSystemWatcher _watcher;
        private readonly Lock _lock = new();
        private Timer? _debounceTimer;
        private bool _disposed;

        public AgentSkillWatcher(
            string agentId,
            string skillsPath,
            IGrainFactory grainFactory,
            ILogger logger,
            int debounceMs)
        {
            _agentId = agentId;
            _grainFactory = grainFactory;
            _logger = logger;
            _debounceMs = debounceMs;

            _watcher = new FileSystemWatcher(skillsPath)
            {
                Filter = "*.md",
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName,
                EnableRaisingEvents = false
            };

            _watcher.Changed += OnChanged;
            _watcher.Created += OnChanged;
            _watcher.Deleted += OnChanged;
            _watcher.Renamed += OnRenamed;
        }

        public void Start() => _watcher.EnableRaisingEvents = true;

        private void OnChanged(object sender, FileSystemEventArgs e) => ScheduleReload();
        private void OnRenamed(object sender, RenamedEventArgs e) => ScheduleReload();

        private void ScheduleReload()
        {
            lock (_lock)
            {
                _debounceTimer?.Dispose();
                _debounceTimer = new Timer(_ => _ = FireReloadAsync(), null, _debounceMs, Timeout.Infinite);
            }
        }

        private async Task FireReloadAsync()
        {
            try
            {
                var grain = _grainFactory.GetGrain<ISkillRegistryGrain>(_agentId);
                await grain.ReloadAsync();
                _logger.LogDebug("SkillWatcherService: reloaded skills for agent {AgentId}", _agentId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "SkillWatcherService: reload failed for agent {AgentId}", _agentId);
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
            lock (_lock)
            {
                _debounceTimer?.Dispose();
                _debounceTimer = null;
            }
        }
    }
}
