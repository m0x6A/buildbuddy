using System.ComponentModel;
using BuildBuddy.Agents.Core.Alerting;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Manager.Models;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Manager.Tools;

public sealed class EmailFlagTool
{
    private readonly Func<string, MessageDisposition, CancellationToken, Task> _markProcessed;
    private readonly IAlertService _alertService;
    private readonly AlertDestination _alertDestination;
    private readonly ILogger<EmailFlagTool> _logger;

    public EmailFlagTool(
        Func<string, MessageDisposition, CancellationToken, Task> markProcessed,
        IAlertService alertService,
        AlertDestination alertDestination,
        ILogger<EmailFlagTool> logger)
    {
        _markProcessed = markProcessed;
        _alertService = alertService;
        _alertDestination = alertDestination;
        _logger = logger;
    }

    [KernelFunction("flag_email_for_review")]
    [Description("Flags an email for human review when confidence score is below threshold. No reply is sent. Raises an operator alert.")]
    public async Task FlagForReviewAsync(EmailSummary email, CancellationToken cancellationToken)
    {
        await _markProcessed(email.MessageId, MessageDisposition.Flagged, cancellationToken);

        var alert = new AlertPayload
        {
            AlertType = AlertType.HumanReviewRequired,
            Severity = AlertSeverity.Medium,
            AgentId = "manager",
            AgentDisplayName = "Manager Agent",
            TriggeredAt = DateTimeOffset.UtcNow,
            Details = new AlertDetails
            {
                ErrorMessage = $"Email requires human review. Subject: {email.Subject}"
            },
            SuggestedAction = $"Review email from {email.Sender} with subject '{email.Subject}'."
        };

        await _alertService.SendAsync(alert, _alertDestination, cancellationToken);

        // Log metadata only — never log email body (FR-007)
        _logger.LogWarning(
            "Email flagged for human review. MessageId={MessageId} Sender={Sender} Subject={Subject}",
            email.MessageId, email.Sender, email.Subject);
    }
}
