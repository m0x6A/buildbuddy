using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BuildBuddy.Agents.Core;
using Microsoft.Extensions.Logging;

namespace BuildBuddy.Agents.Core.Alerting;

public sealed class AlertService : IAlertService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _httpClient;
    private readonly ILogger<AlertService> _logger;
    private readonly IAlertEmailSender? _emailSender;
    private readonly int _retryDelayMs;
    private const int MaxRetries = 3;

    public AlertService(
        HttpClient httpClient,
        ILogger<AlertService> logger,
        IAlertEmailSender? emailSender = null,
        int retryDelayMs = 1000)
    {
        _httpClient = httpClient;
        _logger = logger;
        _emailSender = emailSender;
        _retryDelayMs = retryDelayMs;
    }

    public async Task SendAsync(AlertPayload payload, AlertDestination destination, CancellationToken cancellationToken)
    {
        AgentTelemetry.AlertSent.Add(1,
            new KeyValuePair<string, object?>("alert.type", payload.AlertType.ToString()),
            new KeyValuePair<string, object?>("agent.id", payload.AgentId));

        if (destination.Type == AlertDestinationType.Email)
        {
            await SendEmailAlertAsync(payload, destination.Endpoint, cancellationToken);
            return;
        }

        await SendWebhookAsync(payload, destination.Endpoint, cancellationToken);
    }

    private async Task SendWebhookAsync(AlertPayload payload, string url, CancellationToken cancellationToken)
    {
        var delay = _retryDelayMs;
        for (var attempt = 1; attempt <= MaxRetries; attempt++)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync(url, payload, JsonOptions, cancellationToken);
                if (response.IsSuccessStatusCode)
                    return;

                _logger.LogWarning(
                    "Alert webhook returned {StatusCode} on attempt {Attempt}/{MaxRetries}. AlertId={AlertId}",
                    (int)response.StatusCode, attempt, MaxRetries, payload.AlertId);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex,
                    "Alert webhook request failed on attempt {Attempt}/{MaxRetries}. AlertId={AlertId}",
                    attempt, MaxRetries, payload.AlertId);
            }

            if (attempt < MaxRetries)
                await Task.Delay(delay, cancellationToken);

            delay *= 2;
        }

        _logger.LogError(
            "Alert delivery failed after {MaxRetries} retries. AlertId={AlertId} AgentId={AgentId} Type={AlertType}",
            MaxRetries, payload.AlertId, payload.AgentId, payload.AlertType);
    }

    private async Task SendEmailAlertAsync(AlertPayload payload, string toAddress, CancellationToken cancellationToken)
    {
        if (_emailSender is null)
        {
            _logger.LogError(
                "Email alert destination configured but no IAlertEmailSender registered. AlertId={AlertId}",
                payload.AlertId);
            return;
        }

        try
        {
            await _emailSender.SendAlertEmailAsync(payload, toAddress, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to send email alert. AlertId={AlertId} To={ToAddress}",
                payload.AlertId, toAddress);
        }
    }
}
