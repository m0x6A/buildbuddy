namespace BuildBuddy.Agents.Core.Alerting;

public interface IAlertService
{
    Task SendAsync(AlertPayload payload, AlertDestination destination, CancellationToken cancellationToken);
}

public interface IAlertEmailSender
{
    Task SendAlertEmailAsync(AlertPayload payload, string toAddress, CancellationToken cancellationToken);
}
