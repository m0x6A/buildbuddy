using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Manager.Models;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Manager.Tools;

public sealed class FeedbackSummarizerTool
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _feedbackLogPath;

    public FeedbackSummarizerTool(string feedbackLogPath)
    {
        _feedbackLogPath = feedbackLogPath;
    }

    [KernelFunction("summarize_feedback")]
    [Description("Returns a structured markdown summary of feedback items for a given date range, grouped by category.")]
    public async Task<string> SummarizeAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(_feedbackLogPath))
            return "## Feedback Summary\n\nNo feedback recorded for the specified period.";

        var json = await File.ReadAllTextAsync(_feedbackLogPath, cancellationToken);
        var log = JsonSerializer.Deserialize<FeedbackLog>(json, JsonOptions);
        if (log?.Items is null or { Count: 0 })
            return "## Feedback Summary\n\nNo feedback recorded for the specified period.";

        var items = log.Items
            .Where(i => i.ReceivedAt >= from && i.ReceivedAt <= to)
            .ToList();

        if (items.Count == 0)
            return $"## Feedback Summary ({from:d} – {to:d})\n\nNo feedback received in this period.";

        var grouped = items
            .GroupBy(i => i.Category)
            .OrderByDescending(g => g.Count());

        var sb = new StringBuilder();
        sb.AppendLine($"## Feedback Summary ({from:d} – {to:d})");
        sb.AppendLine();
        sb.AppendLine($"**Total items**: {items.Count}");
        sb.AppendLine($"**High priority**: {items.Count(i => i.IsHighPriority)}");
        sb.AppendLine();
        sb.AppendLine("### By Category");
        sb.AppendLine();

        foreach (var group in grouped)
        {
            var topThemes = group
                .GroupBy(i => i.KeyTheme)
                .OrderByDescending(g => g.Count())
                .Take(3)
                .Select(g => $"`{g.Key}` ({g.Count()})")
                .ToList();

            sb.AppendLine($"- **{group.Key}**: {group.Count()} items — Top themes: {string.Join(", ", topThemes)}");
        }

        return sb.ToString();
    }
}
