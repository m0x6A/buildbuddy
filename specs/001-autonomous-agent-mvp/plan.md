# Implementation Plan: Autonomous Agent Network MVP

**Branch**: `001-autonomous-agent-mvp` | **Date**: 2026-02-20 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/001-autonomous-agent-mvp/spec.md`

## Summary

Build an MVP autonomous agent network with two independently operating agents — a **Manager Agent** (client email + feedback) and a **Developer Agent** (issues, bugs, PRs) — each implemented as a Microsoft Agents SDK `AIAgent` driven by a `BackgroundService` poll loop. Both agents share a common heartbeat infrastructure with proactive operator alerting. Agent persona and capabilities are defined in `AGENT.md` and `skills/<name>/SKILL.md` files following the GitHub Copilot agent skills open standard. Skills can be fetched from an external repository at runtime and hot-reloaded without agent restart, enabling self-improvement. All development follows TDD/BDD per the BuildBuddy constitution.

**User input additions**: Skills system uses `AGENT.md` for core prompts and `skills/` folder with `SKILL.md` files (scripts + tool references). Agents can fetch skills from an external GitHub repository. Skill updates trigger immediate hot-reload via `FileSystemWatcher`.

---

## Technical Context

**Language/Version**: C# — latest (`<LangVersion>latest</LangVersion>`); .NET 10 (LTS)

**Primary Dependencies**:
- `Microsoft.Agents.Core`, `Microsoft.Agents.Builder`, `Microsoft.Agents.AI`, `Microsoft.Agents.AI.OpenAI`, `Microsoft.Agents.Hosting.AspNetCore` — latest preview/stable
- `Microsoft.SemanticKernel` — transitive via `Microsoft.Agents.AI`; `[KernelFunction]` + `[Description]` for tool contracts
- `Microsoft.Graph` — Microsoft 365 email access (Manager Agent)
- `Octokit` — GitHub API: issues, PRs, review comments (Developer Agent)
- `YamlDotNet` — YAML frontmatter parsing for `SKILL.md` and `AGENT.md`
- `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Instrumentation.AspNetCore`, `OpenTelemetry.Exporter.Console`
- `xUnit`, `FluentAssertions`, `Reqnroll`, `NSubstitute`

**Storage**: File-based JSON (no external DB for MVP):
- `heartbeat-status.json` — heartbeat records
- `processed-messages.json` per agent — deduplication log
- `tasks-log.json` per agent — task audit trail
- `feedback-log.json` — categorized feedback items

**Testing**: xUnit + FluentAssertions (unit) · Reqnroll (BDD/acceptance) · NSubstitute (mocking)

**Target Platform**: Linux (Docker via `docker-compose`); local dev on Windows/macOS

**Project Type**: Single .NET solution, four projects

**Performance Goals**:
- Email receipt → agent response: < 5 minutes (SC-004)
- Agent failure → autonomous recovery: < 2 minutes (SC-002)
- Heartbeat interval: 60 s (configurable)
- Operator status query: < 10 seconds (SC-006)
- Skill hot-reload: within 5 seconds of file change

**Constraints**:
- Email body NEVER persisted — in-memory only (FR-007, clarification Q1)
- Secrets from environment variables / Azure Key Vault only (FR-019)
- No autonomous code merge — all PRs require human review (Out of Scope)
- Agents must be failure-isolated — crash of one must not affect the other (FR-017)
- All configuration adjustable without code changes (FR-018)

**Scale/Scope**: 2 agents; MVP volume — tens of emails/day, dozens of issues/week

---

## Constitution Check

| Principle | Status | Notes |
|-----------|--------|-------|
| I. Agent-First SDLC Orchestration | ✅ Pass | Manager + Developer are `AIAgent` instances with `[KernelFunction]` tools. Heartbeat, skill-sync, and alert are deterministic `BackgroundService`s — not agents (per constitution guidance: "if you can write a function, do that"). |
| II. Test-First Development (TDD + BDD) | ✅ Pass | All implementation tasks ordered: failing BDD scenario → failing unit test → implementation → green. Coverage gate ≥ 80%; one integration smoke test per user story. |
| III. Modern Technology Standards | ✅ Pass | .NET 10, C# latest, `Microsoft.Agents.*`, xUnit, Reqnroll, Docker, OpenTelemetry. |
| IV. Observability & Human-in-the-Loop | ✅ Pass | OpenTelemetry traces + metrics + logs on all agents and workers. Human checkpoints at: email escalation (Manager Agent flags, human must act) and PR review (Developer Agent opens draft PR, human must merge). CancellationToken propagated everywhere. |
| V. Security & Responsible AI | ✅ Pass | Secrets via env/Key Vault; email body in-memory only; least-privilege tool scopes (`Mail.Read`+`Mail.Send`, GitHub Issues+PRs+Contents); email content sanitised (stripped to subject/sender) before passed to LLM; user-supplied email content treated as untrusted. |
| VI. Simplicity & YAGNI | ⚠️ Justified exception | External skill repo fetch + `FileSystemWatcher` hot-reload are present, documented requirements. Complexity tracked below. |

---

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|--------------------------------------|
| `SkillSyncService` (external repo fetch) | Explicit user requirement: "agents should be allowed to fetch skills and capabilities from an external repository" | Static skills compiled into the binary satisfies basic configurable prompts but prevents remote teams from updating agent behaviour without a full release cycle |
| `SkillWatcher` (`FileSystemWatcher` hot-reload) | Explicit user requirement: "if a skill is updated it should be incorporated in the agent" | Restart-on-update breaks the autonomous operation guarantee (FR-002); polling-based detection adds unnecessary latency |

---

## Project Structure

### Documentation (this feature)

```text
specs/001-autonomous-agent-mvp/
├── plan.md              ← this file
├── research.md          ← Phase 0 decisions
├── data-model.md        ← entity definitions + AGENT.md / SKILL.md formats
├── quickstart.md        ← getting started guide
├── contracts/
│   ├── tools.md         ← KernelFunction tool contracts (C# signatures)
│   ├── agent-status.md  ← GET /agents/status HTTP response schema
│   └── alert-webhook.md ← outbound alert payload schema
└── tasks.md             ← Phase 2 output (/speckit.tasks — not yet created)
```

### Source Code (repository root)

```text
src/
├── BuildBuddy.Agents.Core/                 ← Shared infrastructure
│   ├── Heartbeat/
│   │   ├── HeartbeatService.cs             ← Emits + persists HeartbeatRecord
│   │   ├── HeartbeatMonitor.cs             ← BackgroundService: detects missed beats
│   │   └── Models/
│   │       └── HeartbeatRecord.cs
│   ├── Skills/
│   │   ├── SkillDefinition.cs              ← Parsed model from SKILL.md
│   │   ├── SkillLoader.cs                  ← YAML frontmatter + markdown body parser
│   │   ├── SkillRegistry.cs                ← Thread-safe in-memory skill registry
│   │   ├── SkillWatcher.cs                 ← FileSystemWatcher: triggers reload on change
│   │   └── SkillSyncService.cs             ← BackgroundService: periodic remote repo pull
│   ├── Processing/
│   │   └── ProcessedMessageLog.cs          ← Durable JSON deduplication log
│   ├── Alerting/
│   │   └── AlertService.cs                 ← Webhook / email alert dispatcher
│   └── AgentWorkerBase.cs                  ← Abstract BackgroundService with heartbeat + skill lifecycle
│
├── BuildBuddy.Agents.Manager/              ← Manager Agent
│   ├── ManagerAgentWorker.cs               ← BackgroundService poll loop
│   ├── ManagerAgent.cs                     ← AIAgent: email + feedback
│   ├── Tools/
│   │   ├── EmailPollerTool.cs              ← [KernelFunction] poll_inbox
│   │   ├── EmailConfidenceScorerTool.cs    ← [KernelFunction] score_email_confidence
│   │   ├── EmailResponderTool.cs           ← [KernelFunction] send_email_response
│   │   ├── EmailFlagTool.cs                ← [KernelFunction] flag_email_for_review
│   │   ├── FeedbackCategorizerTool.cs      ← [KernelFunction] categorize_feedback
│   │   └── FeedbackSummarizerTool.cs       ← [KernelFunction] summarize_feedback
│   └── agents/manager/
│       ├── AGENT.md                        ← Manager persona + system prompt
│       └── skills/
│           ├── check-email/SKILL.md
│           ├── respond-to-client/SKILL.md
│           ├── categorize-feedback/SKILL.md
│           └── flag-urgent/SKILL.md
│
├── BuildBuddy.Agents.Developer/            ← Developer Agent
│   ├── DeveloperAgentWorker.cs             ← BackgroundService poll loop
│   ├── DeveloperAgent.cs                   ← AIAgent: issues + PRs
│   ├── Tools/
│   │   ├── IssuePollerTool.cs              ← [KernelFunction] poll_issues
│   │   ├── IssueClaimerTool.cs             ← [KernelFunction] claim_issue
│   │   ├── FeatureDeveloperTool.cs         ← [KernelFunction] implement_feature
│   │   ├── BugFixerTool.cs                 ← [KernelFunction] fix_bug
│   │   ├── PullRequestTool.cs              ← [KernelFunction] open_pull_request
│   │   └── PrReviewerTool.cs               ← [KernelFunction] review_pull_request
│   └── agents/developer/
│       ├── AGENT.md                        ← Developer persona + system prompt
│       └── skills/
│           ├── claim-issue/SKILL.md
│           ├── develop-feature/SKILL.md
│           ├── fix-bug/SKILL.md
│           └── review-pr/SKILL.md
│
└── BuildBuddy.Agents.Host/                 ← Composition root + HTTP host
    ├── Program.cs                          ← DI wiring, Minimal API status endpoint
    ├── appsettings.json
    ├── appsettings.example.json
    └── Dockerfile

tests/
├── BuildBuddy.Agents.Core.Tests/
│   ├── Unit/
│   │   ├── Skills/
│   │   │   ├── SkillLoaderTests.cs
│   │   │   ├── SkillRegistryTests.cs
│   │   │   └── SkillWatcherTests.cs
│   │   ├── Heartbeat/
│   │   │   ├── HeartbeatServiceTests.cs
│   │   │   └── HeartbeatMonitorTests.cs
│   │   └── Processing/
│   │       └── ProcessedMessageLogTests.cs
│   └── BDD/Features/
│       └── SkillHotReload.feature
│
├── BuildBuddy.Agents.Manager.Tests/
│   ├── Unit/Tools/
│   │   ├── EmailPollerToolTests.cs
│   │   ├── EmailConfidenceScorerToolTests.cs
│   │   └── FeedbackCategorizerToolTests.cs
│   └── BDD/Features/
│       ├── AgentLifecycle.feature          ← maps to US1 Acceptance Scenarios
│       ├── ClientEmailMonitoring.feature   ← maps to US2 Acceptance Scenarios
│       └── FeedbackCollection.feature      ← maps to US3 Acceptance Scenarios
│
├── BuildBuddy.Agents.Developer.Tests/
│   ├── Unit/Tools/
│   │   ├── IssuePollerToolTests.cs
│   │   └── PrReviewerToolTests.cs
│   └── BDD/Features/
│       ├── IssueToFeature.feature          ← maps to US4 Acceptance Scenarios
│       ├── BugResolution.feature           ← maps to US5 Acceptance Scenarios
│       └── PrReview.feature                ← maps to US6 Acceptance Scenarios
│
└── BuildBuddy.Agents.Integration.Tests/
    └── AgentIsolation.feature              ← maps to SC-008
```

**Structure Decision**: Single .NET solution with four projects (Core shared library, Manager agent, Developer agent, Host composition root). This keeps agents independently deployable while sharing heartbeat and skill infrastructure without cross-agent coupling. Test projects mirror source structure with Unit/ and BDD/Features/ subdirectories per agent.

---

## Implementation Sequence (BDD-first ordering)

Each phase starts with a failing BDD scenario, then failing unit tests, then implementation. No production code is written before its corresponding failing test exists.

### Phase A — Core Infrastructure (Unblocks all agents)

1. **A1**: Write failing `SkillHotReload.feature` + unit tests for `SkillLoader`, `SkillRegistry`, `SkillWatcher`
2. **A2**: Implement `SkillLoader` (YAML frontmatter + markdown body parsing)
3. **A3**: Implement `SkillRegistry` (thread-safe; `ReloadAsync()`)
4. **A4**: Implement `SkillWatcher` (`FileSystemWatcher` wrapper; triggers `SkillRegistry.ReloadAsync`)
5. **A5**: Write failing tests for `HeartbeatService` + `HeartbeatMonitor`
6. **A6**: Implement `HeartbeatService` (emit + persist `HeartbeatRecord` to JSON)
7. **A7**: Implement `HeartbeatMonitor` (BackgroundService; detect missed beats; call `AlertService`)
8. **A8**: Implement `AlertService` (webhook + email dispatch with retry)
9. **A9**: Implement `ProcessedMessageLog` (durable JSON deduplication)
10. **A10**: Implement `AgentWorkerBase` (abstract BackgroundService with heartbeat + skill lifecycle)
11. **A11**: Implement `SkillSyncService` (BackgroundService; fetch from GitHub Raw API; write to disk)

### Phase B — Manager Agent

12. **B1**: Write failing `AgentLifecycle.feature` (US1 BDD scenarios for Manager)
13. **B2**: Write failing `ClientEmailMonitoring.feature` (US2 BDD scenarios)
14. **B3**: Write failing `FeedbackCollection.feature` (US3 BDD scenarios)
15. **B4**: Write failing unit tests for all Manager tools
16. **B5**: Implement `EmailPollerTool` (Microsoft Graph `Mail.Read`)
17. **B6**: Implement `EmailConfidenceScorerTool` (LLM-based; metadata only)
18. **B7**: Implement `EmailResponderTool` (Microsoft Graph `Mail.Send`; calls `ProcessedMessageLog`)
19. **B8**: Implement `EmailFlagTool` (calls `AlertService` for human-review notification)
20. **B9**: Implement `FeedbackCategorizerTool` (LLM-based classification; persists `FeedbackItem`)
21. **B10**: Implement `FeedbackSummarizerTool` (aggregation from `feedback-log.json`)
22. **B11**: Write `AGENT.md` and all 4 Manager `SKILL.md` files
23. **B12**: Implement `ManagerAgent` (AIAgent wired with all tools + `SkillRegistry`)
24. **B13**: Implement `ManagerAgentWorker` (extends `AgentWorkerBase`)

### Phase C — Developer Agent

25. **C1**: Write failing BDD features for US4, US5, US6
26. **C2**: Write failing unit tests for all Developer tools
27. **C3**: Implement `IssuePollerTool` (Octokit; filter by label)
28. **C4**: Implement `IssueClaimerTool` (Octokit; add label + assign; calls `ProcessedMessageLog`)
29. **C5**: Implement `FeatureDeveloperTool` (Copilot SDK integration; branch + code changes + PR)
30. **C6**: Implement `BugFixerTool` (Copilot SDK integration; targeted fix + PR with root cause)
31. **C7**: Implement `PullRequestTool` (Octokit; open draft PR)
32. **C8**: Implement `PrReviewerTool` (Copilot SDK integration; structured review comments)
33. **C9**: Write `AGENT.md` and all 4 Developer `SKILL.md` files
34. **C10**: Implement `DeveloperAgent` (AIAgent wired with all tools + `SkillRegistry`)
35. **C11**: Implement `DeveloperAgentWorker` (extends `AgentWorkerBase`)

### Phase D — Host, Status API, and Integration

36. **D1**: Write `AgentIsolation.feature` (integration test: kill Manager, verify Developer unaffected)
37. **D2**: Implement `Program.cs` (DI wiring: both agents, both workers, `SkillSyncService`, `HeartbeatMonitor`)
38. **D3**: Implement `GET /agents/status` + `GET /agents/{agentId}/status` (Minimal API)
39. **D4**: Write `Dockerfile` + `docker-compose.yml`
40. **D5**: Verify all BDD features pass end-to-end in Docker

---

## Key Design Decisions (Summary)

| Decision | Choice | Reference |
|----------|--------|-----------|
| Agent runtime | `Microsoft.Agents.AI` (`AIAgent`) + Semantic Kernel function-calling | research.md #1 |
| Poll loop pattern | `BackgroundService` (`ExecuteAsync` + try/catch + `Task.Delay`) | research.md #2 |
| Skill file format | GitHub Copilot agent skills open standard (`SKILL.md` with YAML frontmatter) | research.md #3 |
| Skill hot reload | `FileSystemWatcher` → `SkillRegistry.ReloadAsync()` | research.md #4 |
| External skill fetch | GitHub Raw Content API via `SkillSyncService` | research.md #5 |
| Email access | Microsoft Graph API (`Mail.Read` + `Mail.Send`; client credentials) | research.md #6 |
| GitHub access | Octokit.NET (PAT or GitHub App installation token) | research.md #7 |
| Deduplication | File-based JSON processed-message ID log | research.md #8 |
| Heartbeat persistence | File-based JSON; monitored by separate `HeartbeatMonitor` service | research.md #9 |
| Observability | OpenTelemetry (traces + metrics + logs); console exporter for MVP | research.md #10 |

---

## OpenTelemetry Instrumentation Plan

| Signal | Instrument | Name | Description |
|--------|-----------|------|-------------|
| Metric | Counter | `agent.heartbeat.emitted` | One per heartbeat emitted, tagged with `agent_id` |
| Metric | Counter | `agent.email.processed` | One per email processed, tagged with `disposition` |
| Metric | Histogram | `agent.email.confidence_score` | Distribution of confidence scores |
| Metric | Counter | `agent.issue.claimed` | One per issue claimed |
| Metric | Counter | `agent.pr.opened` | One per PR opened |
| Metric | Counter | `agent.skill.reloaded` | One per skill hot-reload event |
| Metric | Counter | `agent.alert.sent` | One per alert dispatched, tagged with `alert_type` |
| Trace | Span | `agent.poll_cycle` | One span per poll cycle, with child spans per tool call |
| Log | INFO | `SkillReloaded` | Structured log on every successful skill reload |
| Log | WARNING | `HeartbeatMissed` | Structured log when a missed beat is detected |
| Log | ERROR | `PollCycleFailed` | Structured log on caught exception in poll loop |
