# Research: Autonomous Agent Network MVP

**Branch**: `001-autonomous-agent-mvp` | **Date**: 2026-02-20

## Decision Log

---

### Decision 1: Agent Runtime — Microsoft Agents SDK

**Decision**: Use `Microsoft.Agents.AI` (`AIAgent`) as the agent runtime, backed by `Microsoft.SemanticKernel` for LLM tool-calling dispatch.

**Rationale**: Mandated by the BuildBuddy constitution (Principle III). The SDK provides `AIAgent`, typed tool registration via `[KernelFunction]` + `[Description]` attributes, and native integration with Azure OpenAI / GPT-4o. Tool selection is entirely LLM-driven (function-calling protocol) — the quality of `[Description]` annotations is the primary routing lever.

**Key packages**:
| Package | Purpose |
|---------|---------|
| `Microsoft.Agents.Core` | `IAgent`, `AgentApplication`, message routing |
| `Microsoft.Agents.Builder` | DI extensions (`AddAgent`, `MapAgent`), middleware |
| `Microsoft.Agents.AI` | `AIAgent`, tool dispatch, AI kernel integration |
| `Microsoft.Agents.AI.OpenAI` | Azure OpenAI / OpenAI adapter |
| `Microsoft.Agents.Hosting.AspNetCore` | HTTP endpoint for operator status API |
| `Microsoft.SemanticKernel` | `KernelFunction`, `KernelPlugin`, `Kernel` (transitive via Agents.AI) |

**Alternatives considered**:
- Semantic Kernel standalone (without Agents.AI wrapper): feasible but bypasses the Agents abstraction mandated by constitution.
- Azure AI Agent Service (managed): no local control over poll loops or heartbeat; doesn't support custom BackgroundService pattern.

---

### Decision 2: Long-Running Poll Loop — BackgroundService

**Decision**: Each agent runs as a `BackgroundService` (inheriting `IHostedService`) registered in the .NET Generic Host. The poll loop executes inside `ExecuteAsync`, with `try/catch` + `Task.Delay` providing automatic failure recovery.

**Rationale**: Native .NET pattern for autonomous background work. BackgroundServices are host-isolated: a crash in `ManagerAgentWorker.ExecuteAsync` does NOT propagate to `DeveloperAgentWorker`, satisfying FR-017 (agent isolation). CancellationToken propagated to all tool calls satisfies constitution Principle IV (graceful shutdown).

**Auto-recovery pattern**:
```
ExecuteAsync loop:
  1. Emit heartbeat
  2. Run poll cycle (agent invocation)
  3. Delay(PollInterval)
  catch Exception → log error, Delay(RetryDelay), continue loop
  catch OperationCancelled → break (graceful shutdown)
```

**Alternatives considered**:
- Separate Docker container per agent (process-level isolation): stronger isolation but adds orchestration complexity for MVP; deferred to post-MVP.
- Azure Durable Functions: adds Azure dependency; overkill for 2-agent MVP.

---

### Decision 3: Skill System — GitHub Copilot Agent Skills Open Standard

**Decision**: Adopt the GitHub Copilot Agent Skills open standard for skill file format. Each skill is a folder containing a `SKILL.md` with YAML frontmatter and markdown body. Agent persona is defined in `AGENT.md` at the agent root.

**Standard format**:
```
agents/<agent-name>/
├── AGENT.md              ← system prompt / persona (read once at agent startup + on change)
└── skills/
    └── <skill-name>/
        └── SKILL.md      ← skill definition (frontmatter: name, description; body: instructions)
```

**SKILL.md frontmatter fields**:
| Field | Required | Description |
|-------|----------|-------------|
| `name` | Yes | Must match parent directory name; lowercase, hyphens only |
| `description` | Yes | Used by LLM to decide when to invoke the skill; be specific |
| `tools` | Optional | List of `[KernelFunction]` tool names this skill exercises |
| `scripts` | Optional | Relative paths to executable scripts in the skill folder |
| `user-invokable` | Optional | Whether operator can invoke directly (default: true) |

**Three-level progressive loading** (mirrors GitHub Copilot pattern):
1. Level 1: `name` + `description` — always in the agent's context (lightweight)
2. Level 2: full `SKILL.md` body loaded when the task matches the skill description
3. Level 3: scripts and additional resources in the skill folder, loaded on demand

**Alternatives considered**:
- JSON-based skill definitions: less readable; harder for non-developers to edit.
- Semantic Kernel `.prompty` files: native SK format but non-standard; poorer portability; doesn't match user's GitHub Copilot skill intent.

---

### Decision 4: Skill Hot Reload — FileSystemWatcher

**Decision**: A `SkillWatcher` component wraps `FileSystemWatcher` on each agent's `skills/` directory. On any `.md` file change (create, modify, delete), it triggers `SkillRegistry.ReloadAsync()`, which re-parses all skill files and rebuilds the `KernelPluginCollection` metadata. The agent uses the fresh skill descriptions on its next LLM invocation.

**Rationale**: FR specification states "if a skill is updated it should be incorporated in the agent." `FileSystemWatcher` is the idiomatic .NET primitive for this. Skill reload is non-blocking (async) and the old skill set remains active until the reload completes.

**Key design constraint**: Only skill *metadata* (name, description, instructions) is hot-reloaded. Tool *implementations* (C# `[KernelFunction]` methods) require a process restart to update — this is by design and expected (code changes = redeployment).

**Alternatives considered**:
- Polling the skills directory on a timer: simpler but adds latency; FileSystemWatcher is event-driven (immediate).
- Restart agent process on skill change: breaks autonomous operation guarantee (FR-002).

---

### Decision 5: External Skill Repository Fetch — GitHub Raw Content API

**Decision**: `SkillSyncService` (a `BackgroundService`) periodically fetches skill files from a configured external GitHub repository using the GitHub Raw Content API (unauthenticated for public repos; PAT token for private repos). Downloaded `.md` files overwrite the local `skills/` directory, triggering `SkillWatcher` reload automatically.

**Sync configuration** (in `appsettings.json` / env vars):
```json
{
  "SkillSync": {
    "Enabled": true,
    "RemoteRepo": "https://api.github.com/repos/org/buildbuddy-skills",
    "Branch": "main",
    "SyncInterval": "00:30:00",
    "AgentSkillPaths": {
      "manager": "agents/manager/skills",
      "developer": "agents/developer/skills"
    }
  }
}
```

**Rationale**: GitHub Raw API is simple (single HTTPS GET per file), requires no git tooling in the container, and the PAT token can be stored in the secrets store. `SkillSyncService` writes files to disk and lets `SkillWatcher` handle the reload trigger — clean separation of concerns.

**Alternatives considered**:
- `git pull` inside the container: requires git binary in Docker image and write access to the repo; more complex.
- Custom skill registry API (HTTP endpoint): builds a server-side component that doesn't exist yet; over-engineered for MVP.
- NPM/NuGet skill packages: strong versioning but heavyweight; contradicts YAGNI for 2-skill-set MVP.

---

### Decision 6: Email Access — Microsoft Graph API

**Decision**: Use `Microsoft.Graph` NuGet package to poll a Microsoft 365 / Exchange Online inbox. Authenticate via client credentials flow (service principal) with the `Mail.Read` and `Mail.Send` scopes. Message ID is the Graph `message.Id` (stable identifier used for deduplication log).

**Rationale**: Microsoft Graph is the standard API for Microsoft 365 mailboxes. Client credentials flow means no interactive user login required — fully autonomous. `Mail.Read` + `Mail.Send` are the minimum required scopes (least privilege, Principle V).

**Alternatives considered**:
- IMAP/MailKit: protocol-agnostic but no native Microsoft 365 OAuth2 support; deprecated by Microsoft in favour of Graph API.
- Exchange Web Services (EWS): legacy API being retired by Microsoft.

---

### Decision 7: GitHub Integration — Octokit.NET

**Decision**: Use `Octokit` NuGet package for all GitHub interactions (issue polling, issue status update, PR creation, PR review comments). Authenticate via GitHub App installation token (preferred) or Personal Access Token stored in secrets store.

**Required GitHub permissions** (least privilege per Principle V):
- Issues: Read + Write
- Pull Requests: Read + Write
- Contents: Read + Write (for code changes — Developer Agent only)

**Alternatives considered**:
- GitHub CLI (`gh`) invoked as shell process: brittle, no type safety, harder to test.
- Raw GitHub REST API via `HttpClient`: more control but reimplements what Octokit already provides.

---

### Decision 8: Processed Message Deduplication — File-Based JSON Log

**Decision**: Persist processed email message IDs and claimed GitHub issue numbers as JSON files on disk (one file per agent). Files are loaded into memory at startup and appended atomically on each new entry.

**Format** (`processed-messages.json`):
```json
{
  "processedMessageIds": ["AAMkA...", "AAMkB..."],
  "lastUpdated": "2026-02-20T10:30:00Z"
}
```

**Rationale**: Simplest durable storage that satisfies FR-020 (duplicate prevention across restarts). No external database dependency for MVP. File is small (message IDs are ~120 chars each; hundreds per day = tens of KB).

**Alternatives considered**:
- SQLite: stronger consistency guarantees but adds a dependency for a single-table use case.
- In-memory only: lost on restart, which would allow duplicate sends — unacceptable.

---

### Decision 9: Heartbeat Persistence and Alerting

**Decision**: Heartbeat records written as JSON to a shared file (`heartbeat-status.json`). `HeartbeatMonitor` (a separate `BackgroundService`) reads these records at its check interval and compares `LastHeartbeat` timestamps. If any agent has missed `MissedHeartbeatAlertThreshold` (default: 3) consecutive beats, `AlertService` fires an HTTP POST to the configured webhook URL or sends an email to the operator address.

**Rationale**: File-based heartbeat is sufficient for MVP (single-host deployment). The monitor is a separate service so it can detect a failed agent even when that agent's `BackgroundService` is completely stuck.

**Alternatives considered**:
- In-process monitoring (agent checks its own heartbeat): can't detect a frozen/deadlocked agent.
- External health check endpoint (Kubernetes liveness probe): valid post-MVP but requires container orchestration.

---

### Decision 10: Observability — OpenTelemetry

**Decision**: Every agent worker, tool invocation, skill load, and heartbeat event emits OpenTelemetry signals:
- **Traces**: one span per poll cycle, child spans per tool call
- **Metrics**: `agent.heartbeat.count` (counter), `agent.email.processed` (counter), `agent.email.confidence_score` (histogram), `agent.task.duration` (histogram)
- **Logs**: structured via `ILogger<T>`, exported via OTLP

**Exporter**: Console exporter for MVP (no external OTLP collector required); environment variable `OTEL_EXPORTER_OTLP_ENDPOINT` can redirect to a real collector in production.

**Alternatives considered**:
- Application Insights: Azure-specific; adds cloud dependency for what is fundamentally local MVP logging.
- Prometheus + Grafana: valid post-MVP; adds infrastructure overhead not justified for 2-agent MVP.
