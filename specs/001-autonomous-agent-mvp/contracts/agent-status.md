# Agent Status API Contract

**Branch**: `001-autonomous-agent-mvp` | **Date**: 2026-02-20

Operator-facing HTTP endpoint exposed by `BuildBuddy.Agents.Host` via ASP.NET Core Minimal API. Satisfies FR-003 (operator status visibility within 10 seconds — SC-006).

---

## Endpoint

```
GET /agents/status
GET /agents/{agentId}/status
```

Authentication: not required for MVP (internal network only; add auth post-MVP).

---

## Response Schema

### `GET /agents/status` — All Agents

```json
{
  "queriedAt": "2026-02-20T10:30:00Z",
  "agents": [
    {
      "agentId": "manager",
      "displayName": "Manager Agent",
      "status": "Active",
      "lastHeartbeat": "2026-02-20T10:29:55Z",
      "missedHeartbeats": 0,
      "taskQueueDepth": 3,
      "skillsLoaded": 4,
      "lastSkillReload": "2026-02-20T09:00:00Z",
      "uptime": "PT2H30M"
    },
    {
      "agentId": "developer",
      "displayName": "Developer Agent",
      "status": "Active",
      "lastHeartbeat": "2026-02-20T10:29:58Z",
      "missedHeartbeats": 0,
      "taskQueueDepth": 1,
      "skillsLoaded": 4,
      "lastSkillReload": "2026-02-20T09:00:00Z",
      "uptime": "PT2H30M"
    }
  ]
}
```

### `GET /agents/{agentId}/status` — Single Agent

```json
{
  "agentId": "manager",
  "displayName": "Manager Agent",
  "status": "Active",
  "lastHeartbeat": "2026-02-20T10:29:55Z",
  "missedHeartbeats": 0,
  "taskQueueDepth": 3,
  "skillsLoaded": 4,
  "lastSkillReload": "2026-02-20T09:00:00Z",
  "uptime": "PT2H30M",
  "recentTasks": [
    {
      "taskId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "taskType": "Email",
      "externalId": "AAMkAGVm...",
      "status": "Completed",
      "createdAt": "2026-02-20T10:25:00Z",
      "completedAt": "2026-02-20T10:26:30Z",
      "outcomeDescription": "Responded to client inquiry about project timeline"
    }
  ]
}
```

---

## Status Values

| Value | Meaning |
|-------|---------|
| `Active` | Heartbeat is current; agent is running normally |
| `Degraded` | One or more missed heartbeats (below alert threshold) |
| `Alerting` | Missed heartbeat count met or exceeded threshold; alert sent |
| `Inactive` | Agent not running (no heartbeat received since startup) |

---

## Error Responses

```json
// 404 — Agent not found
{
  "error": "AgentNotFound",
  "message": "No agent with ID 'unknown' is registered"
}

// 503 — Status store unavailable
{
  "error": "StatusUnavailable",
  "message": "Heartbeat status file could not be read"
}
```
