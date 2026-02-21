# Data Model: Autonomous Agent Network MVP

**Branch**: `001-autonomous-agent-mvp` | **Date**: 2026-02-20

## Entity Overview

```
AgentConfiguration ──── HeartbeatRecord (1:many)
        │
        ├──── SkillDefinition (1:many, loaded from SKILL.md files)
        │
        ├──── ProcessedMessageEntry (1:many, deduplication log)
        │
        └──── Task (1:many)
                ├──── EmailTask (subtype)
                ├──── FeedbackTask (subtype)
                ├──── IssueTask (subtype)
                └──── PrReviewTask (subtype)

AlertTarget ──── AgentConfiguration (many:1, each agent has one alert target)
```

---

## AgentConfiguration

Represents a registered agent instance. Loaded from `appsettings.json` at startup.

| Field | Type | Constraints | Notes |
|-------|------|-------------|-------|
| `AgentId` | `string` | Required; unique; e.g. `"manager"`, `"developer"` | Stable identifier across restarts |
| `DisplayName` | `string` | Required | Human-readable name |
| `AgentType` | `enum` | `Manager \| Developer` | Controls which worker and tools are loaded |
| `AgentMdPath` | `string` | Required; must exist at startup | Path to `AGENT.md` persona file |
| `SkillsPath` | `string` | Required; must be a readable directory | Root of the `skills/<name>/SKILL.md` tree |
| `PollInterval` | `TimeSpan` | Default: 60s; min: 10s | How often the agent runs a poll cycle |
| `RetryDelay` | `TimeSpan` | Default: 30s | Delay before retrying after a failed cycle |
| `HeartbeatInterval` | `TimeSpan` | Default: 60s | How often a heartbeat is emitted |
| `MissedHeartbeatThreshold` | `int` | Default: 3; min: 1 | Missed beats before alert fires |
| `ConfidenceThreshold` | `double` | Default: 0.80; range: 0–1 | Manager agent only: min score for auto-response |
| `ExternalSkillSyncEnabled` | `bool` | Default: false | Whether `SkillSyncService` is active for this agent |
| `ExternalSkillRepoUrl` | `string?` | Required if sync enabled | GitHub API base URL for skills repository |
| `ExternalSkillBranch` | `string?` | Default: `"main"` | Branch to pull skills from |
| `ExternalSkillSyncInterval` | `TimeSpan` | Default: 30 min | How often remote skills are pulled |

**State Transitions**:
```
Initializing → Active → (on missed beats) Degraded → (on recovery) Active
                      → (on unrecoverable error) Inactive
```

---

## HeartbeatRecord

A time-stamped liveness signal emitted by a running agent. Persisted to `heartbeat-status.json`.

| Field | Type | Constraints | Notes |
|-------|------|-------------|-------|
| `AgentId` | `string` | Foreign key → AgentConfiguration | |
| `Timestamp` | `DateTimeOffset` | Required | UTC time of emission |
| `Status` | `enum` | `Active \| Degraded \| Error` | Agent's self-reported health |
| `TaskQueueDepth` | `int` | ≥ 0 | Number of tasks currently pending |
| `SequenceNumber` | `long` | Monotonically increasing | Used by monitor to detect gaps |

**File format** (`heartbeat-status.json`):
```json
{
  "records": [
    {
      "agentId": "manager",
      "timestamp": "2026-02-20T10:00:00Z",
      "status": "Active",
      "taskQueueDepth": 2,
      "sequenceNumber": 42
    }
  ]
}
```

---

## SkillDefinition

In-memory model representing one parsed `SKILL.md` file. Not persisted to disk (source of truth is the `.md` file).

| Field | Type | Constraints | Notes |
|-------|------|-------------|-------|
| `SkillId` | `string` | Unique within agent; matches directory name | e.g. `"check-email"` |
| `AgentId` | `string` | Foreign key → AgentConfiguration | |
| `Name` | `string` | Must match directory name; lowercase + hyphens | From YAML frontmatter |
| `Description` | `string` | Required; used as LLM tool description | From YAML frontmatter |
| `ToolNames` | `IReadOnlyList<string>` | May be empty | From optional `tools:` frontmatter field |
| `ScriptPaths` | `IReadOnlyList<string>` | May be empty | Relative paths to scripts in skill folder |
| `InstructionBody` | `string` | Markdown body after frontmatter | Injected into agent context at Level 2 |
| `LoadedAt` | `DateTimeOffset` | Set on parse | Used to detect stale in-memory entries |
| `SourceFilePath` | `string` | Absolute path to the `.md` file | |
| `IsUserInvokable` | `bool` | Default: true | From optional `user-invokable:` frontmatter field |
| `Version` | `string?` | Optional | From optional `version:` frontmatter field |

---

## Task

A unit of work claimed by an agent. Persisted to `tasks-log.json` per agent.

| Field | Type | Constraints | Notes |
|-------|------|-------------|-------|
| `TaskId` | `Guid` | Required; auto-generated | Unique identifier |
| `AgentId` | `string` | Foreign key → AgentConfiguration | |
| `TaskType` | `enum` | `Email \| Feedback \| Issue \| PrReview` | |
| `ExternalId` | `string` | Required | Email message ID, GitHub issue number, or PR number |
| `Status` | `enum` | `Pending \| InProgress \| Completed \| Escalated \| Failed` | |
| `CreatedAt` | `DateTimeOffset` | Set on claim | |
| `CompletedAt` | `DateTimeOffset?` | Set on terminal status | |
| `OutcomeDescription` | `string?` | Summary of what the agent did | e.g. "Responded to client", "Opened PR #42" |
| `EscalationReason` | `string?` | Set when Status = Escalated | |
| `SkillUsed` | `string?` | Name of the skill that handled this task | Observability aid |

**State Transitions**:
```
Pending → InProgress → Completed
                     → Escalated  (confidence below threshold / cannot resolve)
                     → Failed     (unrecoverable error; logged, no retry)
```

---

## ProcessedMessageEntry

Durable deduplication record for emails and claimed issues. Persisted per agent to `processed-messages.json`.

| Field | Type | Constraints | Notes |
|-------|------|-------------|-------|
| `MessageId` | `string` | Required; must be unique within the agent's log | Email Graph ID or GitHub issue/PR number |
| `AgentId` | `string` | Foreign key → AgentConfiguration | |
| `ProcessedAt` | `DateTimeOffset` | Set on first processing | |
| `Disposition` | `enum` | `Responded \| Flagged \| Categorized \| Claimed \| Skipped` | What the agent did |

**File format** (`processed-messages.json`):
```json
{
  "agentId": "manager",
  "entries": [
    {
      "messageId": "AAMkAGVm...",
      "processedAt": "2026-02-20T09:15:00Z",
      "disposition": "Responded"
    }
  ],
  "lastUpdated": "2026-02-20T09:15:00Z"
}
```

---

## FeedbackItem

A categorized client feedback message produced by the Manager Agent. Persisted to `feedback-log.json`.

| Field | Type | Constraints | Notes |
|-------|------|-------------|-------|
| `FeedbackId` | `Guid` | Auto-generated | |
| `SourceMessageId` | `string` | FK → ProcessedMessageEntry.MessageId | |
| `Category` | `enum` | `BugReport \| FeatureRequest \| Praise \| Complaint \| Question \| Other` | |
| `SentimentScore` | `double` | Range: -1 (negative) to +1 (positive) | |
| `UrgencyLevel` | `enum` | `Low \| Medium \| High \| Critical` | |
| `KeyTheme` | `string` | Short phrase summarizing the feedback | |
| `ReceivedAt` | `DateTimeOffset` | Timestamp of original message | |
| `CategorizedAt` | `DateTimeOffset` | When the agent processed it | |
| `IsHighPriority` | `bool` | True when UrgencyLevel = High or Critical | Triggers human-review flag |
| `HumanReviewRequested` | `bool` | Set by agent when IsHighPriority = true | |

---

## AlertTarget

Notification configuration for each agent. Loaded from `appsettings.json`.

| Field | Type | Constraints | Notes |
|-------|------|-------------|-------|
| `AgentId` | `string` | FK → AgentConfiguration | |
| `AlertType` | `enum` | `Email \| Webhook` | |
| `Destination` | `string` | Required | Email address or HTTPS webhook URL |
| `TriggerCondition` | `enum` | `MissedHeartbeat \| AgentError \| Both` | Default: Both |

---

## AGENT.md Format

Each agent has an `AGENT.md` file at `agents/<agent-name>/AGENT.md`. This file defines the agent's persona and system prompt. It is loaded at agent startup and reloaded automatically if it changes.

```markdown
---
name: manager
role: Client Communications Manager
version: 1.0.0
---
# Manager Agent

You are the Manager Agent for BuildBuddy. Your role is to handle all client communication
and feedback processing autonomously on behalf of the development team.

## Your Responsibilities
- Monitor the team inbox and respond to client emails
- Categorize and summarize client feedback
- Escalate communications you cannot confidently handle

## Behaviour Guidelines
- Always be professional, concise, and helpful
- Never send a response with a confidence score below your configured threshold
- Log every action you take with a clear description of what you did and why

## Constraints
- You MUST NOT make commitments about delivery dates or pricing
- You MUST escalate any legal, contractual, or compliance-related emails
- You MUST NOT reveal internal system details in client communications
```

---

## SKILL.md Format

```markdown
---
name: check-email
description: Poll the monitored email inbox for new unprocessed messages. Use at the start of each email processing cycle to discover incoming client communications.
tools:
  - poll_inbox
  - log_message_received
user-invokable: false
version: 1.0.0
---
# Check Email

## Purpose
Scan the monitored inbox for incoming messages that have not yet been recorded
in the processed-message log.

## Instructions
1. Call `poll_inbox` to retrieve messages received since the last poll timestamp
2. For each message, check whether its ID exists in the processed-message log
3. If the ID is already recorded, skip the message entirely
4. For each new message, create a Task entry with status Pending and log the receipt
5. Return the list of new Task IDs for downstream processing

## Error Handling
- If the inbox is unreachable: log a warning with full error context, increment
  the `agent.inbox.unreachable` metric counter, and skip this cycle
- If credentials are expired: emit a Critical alert immediately via AlertService
- If the Graph API rate-limits the request: wait 30 seconds and retry once; if
  still rate-limited, skip this cycle and log a warning

## Expected Output
A list of Task IDs (may be empty if no new messages arrived).
```
