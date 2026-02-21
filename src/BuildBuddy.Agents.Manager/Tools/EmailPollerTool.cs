using System.ComponentModel;
using BuildBuddy.Agents.Manager.Models;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Manager.Tools;

public sealed class EmailPollerTool
{
    private readonly IEmailGraphClient _graphClient;
    private readonly Func<string, Task<bool>> _isProcessed;

    public EmailPollerTool(IEmailGraphClient graphClient, Func<string, Task<bool>> isProcessed)
    {
        _graphClient = graphClient;
        _isProcessed = isProcessed;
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
                if (!await _isProcessed(email.MessageId))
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
