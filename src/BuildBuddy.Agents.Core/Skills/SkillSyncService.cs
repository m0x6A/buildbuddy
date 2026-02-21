using BuildBuddy.Agents.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BuildBuddy.Agents.Core.Skills;

public sealed class SkillSyncService : BackgroundService, ISkillSyncService
{
    private readonly HttpClient _httpClient;
    private readonly SkillSyncOptions _options;
    private readonly ILogger<SkillSyncService> _logger;

    public SkillSyncService(
        HttpClient httpClient,
        SkillSyncOptions options,
        ILogger<SkillSyncService> logger)
    {
        _httpClient = httpClient;
        _options = options;
        _logger = logger;
    }

    public async Task<int> SyncNowAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_options.RemoteBaseUrl) || _options.Skills.Length == 0)
            return 0;

        var count = 0;

        foreach (var skillName in _options.Skills)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            var synced = await TrySyncSkillAsync(skillName, cancellationToken);
            if (synced)
                count++;
        }

        if (count > 0)
            _logger.LogInformation("Skill sync complete: {Count} skills updated.", count);

        return count;
    }

    private async Task<bool> TrySyncSkillAsync(string skillName, CancellationToken cancellationToken)
    {
        var url = $"{_options.RemoteBaseUrl.TrimEnd('/')}/{skillName}/SKILL.md";

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                var content = await _httpClient.GetStringAsync(url, cancellationToken);
                var skillDir = Path.Combine(_options.LocalSkillsPath, skillName);
                Directory.CreateDirectory(skillDir);
                var filePath = Path.Combine(skillDir, "SKILL.md");
                await File.WriteAllTextAsync(filePath, content, cancellationToken);

                _logger.LogInformation("Skill synced: {SkillName}", skillName);
                AgentTelemetry.SkillSynced.Add(1,
                    new KeyValuePair<string, object?>("skill.name", skillName));
                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Failed to sync skill '{SkillName}' (attempt {Attempt}/3)", skillName, attempt);

                if (attempt < 3)
                    await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)), cancellationToken);
                else
                    _logger.LogError("Skill sync failed after 3 attempts for '{SkillName}'", skillName);
            }
        }

        return false;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
            return;

        _logger.LogInformation("SkillSyncService started. Interval={Interval}", _options.SyncInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            await SyncNowAsync(stoppingToken);

            try
            {
                await Task.Delay(_options.SyncInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("SkillSyncService stopped.");
    }
}
