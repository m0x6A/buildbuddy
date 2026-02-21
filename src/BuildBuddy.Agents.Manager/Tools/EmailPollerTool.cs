using System.ComponentModel;
using BuildBuddy.Agents.Core.Processing;
using BuildBuddy.Agents.Manager.Models;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Manager.Tools;

public sealed class EmailPollerTool
{
    private readonly IEmailGraphClient _graphClient;
    private readonly ProcessedMessageLog _processedLog;

    public EmailPollerTool(IEmailGraphClient graphClient, ProcessedMessageLog processedLog)
    {
        _graphClient = graphClient;
        _processedLog = processedLog;
    }

    [KernelFunction("poll_inbox")]
    [Description("Polls the monitored email inbox and returns unprocessed email summaries (metadata only — no body).")]
    public async Task<IReadOnlyList<EmailSummary>> PollInboxAsync(CancellationToken cancellationToken)
    {
        try
        {
            var emails = await _graphClient.GetUnreadEmailsAsync(cancellationToken);
            var unprocessed = new List<EmailSummary>();

            foreach (var email in emails)
            {
                if (!await _processedLog.IsProcessedAsync(email.MessageId, cancellationToken))
                    unprocessed.Add(email);
            }

            return unprocessed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Graph API failures should not crash the agent — return empty list
            return [];
        }
    }
}
