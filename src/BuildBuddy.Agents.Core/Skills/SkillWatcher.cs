namespace BuildBuddy.Agents.Core.Skills;

public sealed class SkillWatcher : IDisposable
{
    private readonly FileSystemWatcher _watcher;
    private readonly Func<CancellationToken, Task> _onReload;
    private readonly int _debounceMs;
    private Timer? _debounceTimer;
    private readonly Lock _lock = new();
    private bool _disposed;

    public SkillWatcher(
        string skillsPath,
        Func<CancellationToken, Task> onReload,
        int debounceMs = 500)
    {
        _onReload = onReload;
        _debounceMs = debounceMs;

        Directory.CreateDirectory(skillsPath);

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
            _debounceTimer = new Timer(
                _ => _ = FireReloadAsync(),
                null,
                _debounceMs,
                Timeout.Infinite);
        }
    }

    private async Task FireReloadAsync()
    {
        try
        {
            await _onReload(CancellationToken.None);
        }
        catch
        {
            // Swallow — caller's reload function should handle its own errors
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
