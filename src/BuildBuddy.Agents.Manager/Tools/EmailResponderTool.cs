using System.ComponentModel;
using BuildBuddy.Agents.Core;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Manager.Models;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Manager.Tools;

public sealed class EmailResponderTool
{
    private readonly IEmailGraphClient _graphClient;
    private readonly Func<string, MessageDisposition, CancellationToken, Task> _markProcessed;
    private readonly ILogger<EmailResponderTool> _logger;

    public EmailResponderTool(
        IEmailGraphClient graphClient,
        Func<string, MessageDisposition, CancellationToken, Task> markProcessed,
        ILogger<EmailResponderTool> logger)
    {
        _graphClient = graphClient;
        _markProcessed = markProcessed;
        _logger = logger;
    }

    [KernelFunction("send_email_response")]
    [Description("Sends an autonomous reply to a client email and records the action. Only called when confidence score meets threshold.")]
    public async Task<bool> RespondAsync(
        EmailSummary email,
        string replyBody,
        CancellationToken cancellationToken)
    {
        try
        {
            await _graphClient.SendReplyAsync(email.MessageId, replyBody, cancellationToken);
            await _markProcessed(email.MessageId, MessageDisposition.Responded, cancellationToken);

            AgentTelemetry.EmailProcessed.Add(1,
                new KeyValuePair<string, object?>("disposition", "responded"));

            // Log metadata only — never log email body (FR-007)
            _logger.LogInformation(
                "Email responded. MessageId={MessageId} Sender={Sender} Subject={Subject}",
                email.MessageId, email.Sender, email.Subject);

            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex,
                "Failed to send email response. MessageId={MessageId}", email.MessageId);
            return false;
        }
    }
}
