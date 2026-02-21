# Alert Webhook Contract

**Branch**: `001-autonomous-agent-mvp` | **Date**: 2026-02-20

Outbound payload sent by `AlertService` when an agent misses the configured number of consecutive heartbeats (FR-021). The destination is configured per-agent in `appsettings.json` and can be a webhook URL or email address.

---

## Webhook Payload

**Method**: `POST`
**Content-Type**: `application/json`

```json
{
  "alertId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "alertType": "MissedHeartbeat",
  "severity": "High",
  "agentId": "manager",
  "agentDisplayName": "Manager Agent",
  "triggeredAt": "2026-02-20T10:35:00Z",
  "details": {
    "missedHeartbeatCount": 3,
    "lastHeartbeat": "2026-02-20T10:32:00Z",
    "heartbeatInterval": "00:01:00",
    "taskQueueDepthAtLastHeartbeat": 2
  },
  "suggestedAction": "Check agent logs and verify the host process is running. The agent will attempt automatic recovery."
}
```

---

## Alert Types

| `alertType` | `severity` | Trigger Condition |
|------------|-----------|------------------|
| `MissedHeartbeat` | `High` | Agent missed N consecutive heartbeats (configurable; default: 3) |
| `AgentError` | `High` | Agent's poll loop threw an unhandled exception |
| `CredentialExpired` | `Critical` | Tool call returned an authentication failure |
| `SkillSyncFailed` | `Medium` | External skill fetch failed after 3 retries |

---

## Email Alert Format (when AlertType = Email)

When the alert destination is an email address, `AlertService` sends an email via the same Microsoft Graph client used by the Manager Agent:

**Subject**: `[BuildBuddy Alert] {Severity}: {AgentDisplayName} — {AlertType}`

**Body**:
```
BuildBuddy Agent Alert
======================
Agent:     Manager Agent (manager)
Alert:     MissedHeartbeat
Severity:  High
Time:      2026-02-20 10:35:00 UTC

Details:
  Missed heartbeats:     3 of 3 threshold
  Last heartbeat:        2026-02-20 10:32:00 UTC
  Queue depth at last:   2 tasks

Suggested action:
  Check agent logs and verify the host process is running.
  The agent will attempt automatic recovery.

Alert ID: 7c9e6679-7425-40de-944b-e07fc1f90ae7
```

---

## Retry Policy

`AlertService` retries failed webhook deliveries up to 3 times with exponential backoff (1s, 2s, 4s). After 3 failures, the alert is written to the local alert log only and a warning is logged via `ILogger`.
